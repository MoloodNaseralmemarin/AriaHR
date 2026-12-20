using System.Security.Claims;
using AriaHR.Modules.Identity.Domain.Entities;
using AriaHR.Modules.Identity.Infrastructure.Persistence;
using AriaHR.Modules.Identity.Infrastructure.Services;
using AriaHR.Modules.Organization.Domain.Entities;
using AriaHR.Modules.Organization.Infrastructure.Persistence;
using AriaHR.Modules.Organization.Infrastructure.Services;
using AriaHR.Modules.Reporting.API.Controllers;
using AriaHR.Modules.Reporting.Application.Common;
using AriaHR.Modules.Reporting.Application.DTOs;
using AriaHR.Modules.Reporting.Application.Security;
using AriaHR.Modules.Reporting.Application.UseCases.GetEmployeeDirectory;
using AriaHR.Modules.Reporting.Application.UseCases.GetEmployeeHeadcount;
using AriaHR.Shared.Services;
using AriaHR.Shared.Utils;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace AriaHR.Modules.Reporting.Tests;

public class EmployeeDirectoryTests
{
    private static int _nationalCodeCounter;
    private static int _phoneCounter;

    private static (OrganizationDbContext OrgDb, IdentityDbContext IdentityDb) CreateDbContexts()
    {
        var databaseName = Guid.NewGuid().ToString();

        var orgOptions = new DbContextOptionsBuilder<OrganizationDbContext>()
            .UseInMemoryDatabase(databaseName)
            .Options;

        var identityOptions = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseInMemoryDatabase(databaseName)
            .Options;

        return (new OrganizationDbContext(orgOptions), new IdentityDbContext(identityOptions));
    }

    private static CurrentUserService CreateCurrentUser(string role, Guid? organizationId = null)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
            new(ClaimTypes.Role, role)
        };

        if (organizationId.HasValue)
        {
            claims.Add(new Claim("organization_id", organizationId.Value.ToString()));
        }

        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"))
        };

        return new CurrentUserService(new HttpContextAccessor { HttpContext = httpContext });
    }

    private static EmployeeReportsController CreateController(
        OrganizationDbContext orgDb,
        IdentityDbContext identityDb,
        string role,
        Guid? organizationId = null)
    {
        var scopeResolver = new ReportingOrganizationScopeResolver(CreateCurrentUser(role, organizationId));
        var employeeReadService = new EmployeeReportingReadService(orgDb);
        var identityReadService = new IdentityUserReportingReadService(identityDb);
        var directoryUseCase = new GetEmployeeDirectoryUseCase(
            scopeResolver,
            employeeReadService,
            identityReadService);

        return new EmployeeReportsController(
            Mock.Of<IGetEmployeeHeadcountUseCase>(),
            directoryUseCase);
    }

    private static User CreateUser(
        Guid organizationId,
        Guid? id = null,
        string firstName = "Ali",
        string lastName = "Rezaei",
        bool isDeleted = false)
    {
        var sequence = Interlocked.Increment(ref _phoneCounter);

        return new User
        {
            Id = id ?? Guid.NewGuid(),
            FirstName = firstName,
            LastName = lastName,
            PhoneNumber = $"0912{sequence:D7}",
            OrganizationId = organizationId,
            IsActive = true,
            IsDeleted = isDeleted,
            CreatedAtUtc = DateTime.UtcNow
        };
    }

    private static Employee CreateEmployee(
        Guid organizationId,
        Guid? userId = null,
        Guid? id = null,
        string? personnelCode = null,
        bool isActive = true,
        bool isDeleted = false,
        bool hasProfileImage = false)
    {
        var sequence = Interlocked.Increment(ref _nationalCodeCounter);

        return new Employee
        {
            Id = id ?? Guid.NewGuid(),
            UserId = userId ?? Guid.NewGuid(),
            OrganizationId = organizationId,
            PersonnelCode = personnelCode ?? $"P-{sequence:D6}",
            NationalCode = sequence.ToString("D10"),
            BirthDate = new DateOnly(1990, 1, 1),
            HireDate = new DateOnly(2020, 1, 1),
            IsActive = isActive,
            IsDeleted = isDeleted,
            ProfileImage = hasProfileImage ? new byte[] { 1, 2, 3 } : null,
            CreatedAtUtc = DateTime.UtcNow
        };
    }

    private static ReportResponse<ReportPage<EmployeeDirectoryReportItemDto>> AssertOk(
        IActionResult actionResult)
    {
        var okResult = Assert.IsType<OkObjectResult>(actionResult);
        return Assert.IsType<ReportResponse<ReportPage<EmployeeDirectoryReportItemDto>>>(okResult.Value);
    }

    [Fact]
    public async Task SystemAdmin_WithOrganizationFilter_ReturnsOnlyRequestedOrganizationEmployees()
    {
        var (orgDb, identityDb) = CreateDbContexts();
        using var _ = orgDb;
        using var __ = identityDb;

        var organizationA = Guid.NewGuid();
        var organizationB = Guid.NewGuid();

        var userA = CreateUser(organizationA, firstName: "Sara", lastName: "Ahmadi");
        var userB = CreateUser(organizationB, firstName: "Ali", lastName: "Rezaei");
        identityDb.Users.AddRange(userA, userB);

        var employeeA = CreateEmployee(
            organizationA,
            userA.Id,
            personnelCode: "EMP-001",
            isActive: true,
            hasProfileImage: true);
        var employeeB = CreateEmployee(organizationB, userB.Id, personnelCode: "EMP-002");
        orgDb.Employees.AddRange(employeeA, employeeB);

        await identityDb.SaveChangesAsync();
        await orgDb.SaveChangesAsync();

        var controller = CreateController(orgDb, identityDb, "SystemAdmin");

        var result = AssertOk(await controller.GetDirectory(
            organizationA,
            null,
            null,
            CancellationToken.None));

        var item = Assert.Single(result.Data.Items);
        Assert.Equal(employeeA.Id, item.EmployeeId);
        Assert.Equal("Sara", item.FirstName);
        Assert.Equal("Ahmadi", item.LastName);
        Assert.Equal("EMP-001", item.PersonnelCode);
        Assert.Equal(organizationA, item.OrganizationId);
        Assert.True(item.IsActive);
        Assert.Equal($"/api/organizations/employees/{employeeA.Id}/profile-image", item.ProfileImageUrl);
        Assert.Equal(1, result.Data.TotalCount);
        Assert.Equal(1, result.Data.Page);
        Assert.Equal(20, result.Data.PageSize);
        Assert.Equal(1, result.Data.TotalPages);
    }

    [Fact]
    public async Task SystemAdmin_WithoutOrganizationFilter_ReturnsEmployeesFromAllOrganizations()
    {
        var (orgDb, identityDb) = CreateDbContexts();
        using var _ = orgDb;
        using var __ = identityDb;

        var organizationA = Guid.NewGuid();
        var organizationB = Guid.NewGuid();

        var userA = CreateUser(organizationA, firstName: "Sara", lastName: "Ahmadi");
        var userB = CreateUser(organizationB, firstName: "Ali", lastName: "Rezaei");
        identityDb.Users.AddRange(userA, userB);

        orgDb.Employees.AddRange(
            CreateEmployee(organizationA, userA.Id, personnelCode: "EMP-001"),
            CreateEmployee(organizationB, userB.Id, personnelCode: "EMP-002"));

        await identityDb.SaveChangesAsync();
        await orgDb.SaveChangesAsync();

        var controller = CreateController(orgDb, identityDb, "SystemAdmin");

        var result = AssertOk(await controller.GetDirectory(
            null,
            null,
            null,
            CancellationToken.None));

        Assert.Equal(2, result.Data.TotalCount);
        Assert.Equal(2, result.Data.Items.Count);
        Assert.Equal(
            new[] { organizationA, organizationB }.OrderBy(id => id),
            result.Data.Items.Select(item => item.OrganizationId).OrderBy(id => id));
        Assert.Equal(new[] { "Sara", "Ali" }, result.Data.Items.Select(item => item.FirstName));
    }

    [Fact]
    public async Task CenterManager_WithoutOrganizationFilter_ReturnsOwnOrganizationEmployees()
    {
        var (orgDb, identityDb) = CreateDbContexts();
        using var _ = orgDb;
        using var __ = identityDb;

        var ownOrganization = Guid.NewGuid();
        var otherOrganization = Guid.NewGuid();

        var ownUser = CreateUser(ownOrganization, firstName: "Sara", lastName: "Ahmadi");
        var otherUser = CreateUser(otherOrganization, firstName: "Ali", lastName: "Rezaei");
        identityDb.Users.AddRange(ownUser, otherUser);

        orgDb.Employees.AddRange(
            CreateEmployee(ownOrganization, ownUser.Id, personnelCode: "EMP-001"),
            CreateEmployee(ownOrganization, personnelCode: "EMP-002"),
            CreateEmployee(otherOrganization, otherUser.Id, personnelCode: "EMP-003"));

        await identityDb.SaveChangesAsync();
        await orgDb.SaveChangesAsync();

        var controller = CreateController(orgDb, identityDb, "CenterManager", ownOrganization);

        var result = AssertOk(await controller.GetDirectory(
            null,
            null,
            null,
            CancellationToken.None));

        Assert.Equal(2, result.Data.TotalCount);
        Assert.All(result.Data.Items, item => Assert.Equal(ownOrganization, item.OrganizationId));
        Assert.DoesNotContain(result.Data.Items, item => item.PersonnelCode == "EMP-003");
    }

    [Fact]
    public async Task CenterManager_WithOwnOrganizationFilter_ReturnsOwnOrganizationEmployees()
    {
        var (orgDb, identityDb) = CreateDbContexts();
        using var _ = orgDb;
        using var __ = identityDb;

        var ownOrganization = Guid.NewGuid();
        var otherOrganization = Guid.NewGuid();

        orgDb.Employees.AddRange(
            CreateEmployee(ownOrganization, personnelCode: "EMP-001"),
            CreateEmployee(otherOrganization, personnelCode: "EMP-002"));
        await orgDb.SaveChangesAsync();

        var controller = CreateController(orgDb, identityDb, "CenterManager", ownOrganization);

        var result = AssertOk(await controller.GetDirectory(
            ownOrganization,
            null,
            null,
            CancellationToken.None));

        var item = Assert.Single(result.Data.Items);
        Assert.Equal(ownOrganization, item.OrganizationId);
        Assert.Equal("EMP-001", item.PersonnelCode);
        Assert.Equal(1, result.Data.TotalCount);
    }

    [Fact]
    public async Task CenterManager_RequestingOtherOrganization_ReturnsForbid()
    {
        var (orgDb, identityDb) = CreateDbContexts();
        using var _ = orgDb;
        using var __ = identityDb;

        var ownOrganization = Guid.NewGuid();
        var otherOrganization = Guid.NewGuid();

        orgDb.Employees.Add(CreateEmployee(otherOrganization));
        await orgDb.SaveChangesAsync();

        var controller = CreateController(orgDb, identityDb, "CenterManager", ownOrganization);

        var actionResult = await controller.GetDirectory(
            otherOrganization,
            null,
            null,
            CancellationToken.None);

        Assert.IsType<ForbidResult>(actionResult);
    }

    [Fact]
    public async Task CenterManager_WithoutOrganizationClaim_ReturnsForbid()
    {
        var (orgDb, identityDb) = CreateDbContexts();
        using var _ = orgDb;
        using var __ = identityDb;

        orgDb.Employees.Add(CreateEmployee(Guid.NewGuid()));
        await orgDb.SaveChangesAsync();

        var controller = CreateController(orgDb, identityDb, "CenterManager");

        var actionResult = await controller.GetDirectory(
            null,
            null,
            null,
            CancellationToken.None);

        Assert.IsType<ForbidResult>(actionResult);
    }

    [Fact]
    public async Task GetDirectory_ExcludesSoftDeletedEmployees()
    {
        var (orgDb, identityDb) = CreateDbContexts();
        using var _ = orgDb;
        using var __ = identityDb;

        var organization = Guid.NewGuid();

        orgDb.Employees.AddRange(
            CreateEmployee(organization, personnelCode: "EMP-001"),
            CreateEmployee(organization, personnelCode: "EMP-002", isDeleted: true),
            CreateEmployee(organization, personnelCode: "EMP-003", isDeleted: true));

        await orgDb.SaveChangesAsync();

        var controller = CreateController(orgDb, identityDb, "SystemAdmin");

        var result = AssertOk(await controller.GetDirectory(
            organization,
            null,
            null,
            CancellationToken.None));

        Assert.Equal(1, result.Data.TotalCount);
        var item = Assert.Single(result.Data.Items);
        Assert.Equal("EMP-001", item.PersonnelCode);
    }

    [Fact]
    public async Task GetDirectory_FirstMiddleAndLastPage_ReturnExpectedItems()
    {
        var (orgDb, identityDb) = CreateDbContexts();
        using var _ = orgDb;
        using var __ = identityDb;

        var organization = Guid.NewGuid();

        orgDb.Employees.AddRange(
            CreateEmployee(organization, personnelCode: "EMP-005"),
            CreateEmployee(organization, personnelCode: "EMP-001"),
            CreateEmployee(organization, personnelCode: "EMP-004"),
            CreateEmployee(organization, personnelCode: "EMP-002"),
            CreateEmployee(organization, personnelCode: "EMP-003"));

        await orgDb.SaveChangesAsync();

        var controller = CreateController(orgDb, identityDb, "SystemAdmin");

        var firstPage = AssertOk(await controller.GetDirectory(
            organization,
            1,
            2,
            CancellationToken.None));
        var middlePage = AssertOk(await controller.GetDirectory(
            organization,
            2,
            2,
            CancellationToken.None));
        var lastPage = AssertOk(await controller.GetDirectory(
            organization,
            3,
            2,
            CancellationToken.None));
        var beyondLastPage = AssertOk(await controller.GetDirectory(
            organization,
            4,
            2,
            CancellationToken.None));

        Assert.Equal(5, firstPage.Data.TotalCount);
        Assert.Equal(3, firstPage.Data.TotalPages);
        Assert.Equal(new[] { "EMP-001", "EMP-002" }, firstPage.Data.Items.Select(i => i.PersonnelCode));
        Assert.Equal(new[] { "EMP-003", "EMP-004" }, middlePage.Data.Items.Select(i => i.PersonnelCode));
        Assert.Equal(new[] { "EMP-005" }, lastPage.Data.Items.Select(i => i.PersonnelCode));
        Assert.Empty(beyondLastPage.Data.Items);
        Assert.Equal(5, beyondLastPage.Data.TotalCount);
        Assert.Equal(3, beyondLastPage.Data.TotalPages);
    }

    [Fact]
    public async Task GetDirectory_EmptyOrganization_ReturnsEmptyPage()
    {
        var (orgDb, identityDb) = CreateDbContexts();
        using var _ = orgDb;
        using var __ = identityDb;

        var controller = CreateController(orgDb, identityDb, "SystemAdmin");

        var result = AssertOk(await controller.GetDirectory(
            Guid.NewGuid(),
            null,
            null,
            CancellationToken.None));

        Assert.Empty(result.Data.Items);
        Assert.Equal(0, result.Data.TotalCount);
        Assert.Equal(0, result.Data.TotalPages);
        Assert.Equal(1, result.Data.Page);
        Assert.Equal(20, result.Data.PageSize);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(-1, 20)]
    [InlineData(1, 0)]
    [InlineData(1, -5)]
    [InlineData(1, 101)]
    public async Task GetDirectory_InvalidPagination_ReturnsBadRequest(int page, int pageSize)
    {
        var (orgDb, identityDb) = CreateDbContexts();
        using var _ = orgDb;
        using var __ = identityDb;

        var controller = CreateController(orgDb, identityDb, "SystemAdmin");

        var actionResult = await controller.GetDirectory(
            null,
            page,
            pageSize,
            CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(actionResult);
        var problem = Assert.IsType<ProblemDetails>(badRequest.Value);
        Assert.Equal(StatusCodes.Status400BadRequest, problem.Status);
    }

    [Fact]
    public async Task GetDirectory_MaximumPageSize_IsAccepted()
    {
        var (orgDb, identityDb) = CreateDbContexts();
        using var _ = orgDb;
        using var __ = identityDb;

        var controller = CreateController(orgDb, identityDb, "SystemAdmin");

        var result = AssertOk(await controller.GetDirectory(
            null,
            1,
            100,
            CancellationToken.None));

        Assert.Equal(100, result.Data.PageSize);
    }

    [Fact]
    public async Task GetDirectory_SimilarPersonnelCodes_AreOrderedDeterministicallyByEmployeeId()
    {
        var (orgDb, identityDb) = CreateDbContexts();
        using var _ = orgDb;
        using var __ = identityDb;

        var organizationA = Guid.NewGuid();
        var organizationB = Guid.NewGuid();
        var firstId = new Guid("00000000-0000-0000-0000-000000000001");
        var secondId = new Guid("00000000-0000-0000-0000-000000000002");
        var thirdId = new Guid("00000000-0000-0000-0000-000000000003");

        orgDb.Employees.AddRange(
            CreateEmployee(organizationB, id: thirdId, personnelCode: "EMP-001"),
            CreateEmployee(organizationA, id: firstId, personnelCode: "EMP-001"),
            CreateEmployee(organizationA, id: secondId, personnelCode: "EMP-001"));

        await orgDb.SaveChangesAsync();

        var controller = CreateController(orgDb, identityDb, "SystemAdmin");

        var firstPage = AssertOk(await controller.GetDirectory(
            null,
            1,
            1,
            CancellationToken.None));
        var secondPage = AssertOk(await controller.GetDirectory(
            null,
            2,
            1,
            CancellationToken.None));
        var thirdPage = AssertOk(await controller.GetDirectory(
            null,
            3,
            1,
            CancellationToken.None));

        Assert.Equal(firstId, firstPage.Data.Items.Single().EmployeeId);
        Assert.Equal(secondId, secondPage.Data.Items.Single().EmployeeId);
        Assert.Equal(thirdId, thirdPage.Data.Items.Single().EmployeeId);
        Assert.Equal(3, secondPage.Data.TotalCount);
        Assert.Equal(3, secondPage.Data.TotalPages);
    }

    [Fact]
    public async Task GetDirectory_SoftDeletedIdentityUser_ReturnsEmptyNames()
    {
        var (orgDb, identityDb) = CreateDbContexts();
        using var _ = orgDb;
        using var __ = identityDb;

        var organization = Guid.NewGuid();
        var user = CreateUser(
            organization,
            firstName: "Sara",
            lastName: "Ahmadi",
            isDeleted: true);

        identityDb.Users.Add(user);
        orgDb.Employees.Add(CreateEmployee(organization, user.Id, personnelCode: "EMP-001"));

        await identityDb.SaveChangesAsync();
        await orgDb.SaveChangesAsync();

        var controller = CreateController(orgDb, identityDb, "SystemAdmin");

        var result = AssertOk(await controller.GetDirectory(
            organization,
            null,
            null,
            CancellationToken.None));

        var item = Assert.Single(result.Data.Items);
        Assert.Equal(string.Empty, item.FirstName);
        Assert.Equal(string.Empty, item.LastName);
        Assert.Null(item.ProfileImageUrl);
    }

    [Fact]
    public async Task GetDirectory_ReturnsStandardEnvelope()
    {
        var (orgDb, identityDb) = CreateDbContexts();
        using var _ = orgDb;
        using var __ = identityDb;

        var organization = Guid.NewGuid();
        orgDb.Employees.Add(CreateEmployee(organization, personnelCode: "EMP-001"));
        await orgDb.SaveChangesAsync();

        var beforeUtc = DateTime.UtcNow;
        var controller = CreateController(orgDb, identityDb, "SystemAdmin");

        var result = AssertOk(await controller.GetDirectory(
            organization,
            null,
            null,
            CancellationToken.None));

        Assert.Equal(TimezoneHelper.IranTimeZoneId, result.TimeZone);
        Assert.Equal(DateTimeKind.Utc, result.GeneratedAtUtc.Kind);
        Assert.InRange(result.GeneratedAtUtc, beforeUtc.AddSeconds(-1), DateTime.UtcNow.AddSeconds(1));
    }
}
