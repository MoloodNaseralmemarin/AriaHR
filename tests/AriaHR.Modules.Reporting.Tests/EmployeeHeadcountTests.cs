using System.Security.Claims;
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

public class EmployeeHeadcountTests
{
    private static int _nationalCodeCounter;

    private static OrganizationDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<OrganizationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        return new OrganizationDbContext(options);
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
        OrganizationDbContext dbContext,
        string role,
        Guid? organizationId = null)
    {
        var scopeResolver = new ReportingOrganizationScopeResolver(CreateCurrentUser(role, organizationId));
        var readService = new EmployeeReportingReadService(dbContext);
        var useCase = new GetEmployeeHeadcountUseCase(scopeResolver, readService);

        return new EmployeeReportsController(useCase, Mock.Of<IGetEmployeeDirectoryUseCase>());
    }

    private static Employee CreateEmployee(Guid organizationId, bool isActive, bool isDeleted = false)
    {
        var sequence = Interlocked.Increment(ref _nationalCodeCounter);

        return new Employee
        {
            Id = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            OrganizationId = organizationId,
            PersonnelCode = $"P-{sequence}",
            NationalCode = sequence.ToString("D10"),
            BirthDate = new DateOnly(1990, 1, 1),
            HireDate = new DateOnly(2020, 1, 1),
            IsActive = isActive,
            IsDeleted = isDeleted,
            CreatedAtUtc = DateTime.UtcNow
        };
    }

    [Fact]
    public async Task SystemAdmin_WithOrganizationFilter_ReturnsOnlyRequestedOrganizationCounts()
    {
        using var dbContext = CreateDbContext();
        var organizationA = Guid.NewGuid();
        var organizationB = Guid.NewGuid();

        dbContext.Employees.AddRange(
            CreateEmployee(organizationA, isActive: true),
            CreateEmployee(organizationA, isActive: false),
            CreateEmployee(organizationB, isActive: true),
            CreateEmployee(organizationB, isActive: true));
        await dbContext.SaveChangesAsync();

        var controller = CreateController(dbContext, "SystemAdmin");

        var actionResult = await controller.GetHeadcount(organizationA, CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(actionResult);
        var response = Assert.IsType<ReportResponse<EmployeeHeadcountReportDto>>(okResult.Value);
        Assert.Equal(organizationA, response.Data.OrganizationId);
        Assert.Equal(1, response.Data.ActiveCount);
        Assert.Equal(1, response.Data.InactiveCount);
        Assert.Equal(2, response.Data.TotalCount);
    }

    [Fact]
    public async Task SystemAdmin_WithoutOrganizationFilter_ReturnsAllOrganizationsCounts()
    {
        using var dbContext = CreateDbContext();
        var organizationA = Guid.NewGuid();
        var organizationB = Guid.NewGuid();

        dbContext.Employees.AddRange(
            CreateEmployee(organizationA, isActive: true),
            CreateEmployee(organizationA, isActive: false),
            CreateEmployee(organizationB, isActive: true),
            CreateEmployee(organizationB, isActive: true));
        await dbContext.SaveChangesAsync();

        var controller = CreateController(dbContext, "SystemAdmin");

        var actionResult = await controller.GetHeadcount(null, CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(actionResult);
        var response = Assert.IsType<ReportResponse<EmployeeHeadcountReportDto>>(okResult.Value);
        Assert.Null(response.Data.OrganizationId);
        Assert.Equal(3, response.Data.ActiveCount);
        Assert.Equal(1, response.Data.InactiveCount);
        Assert.Equal(4, response.Data.TotalCount);
    }

    [Fact]
    public async Task CenterManager_WithoutOrganizationFilter_ReturnsOwnOrganizationCounts()
    {
        using var dbContext = CreateDbContext();
        var ownOrganization = Guid.NewGuid();
        var otherOrganization = Guid.NewGuid();

        dbContext.Employees.AddRange(
            CreateEmployee(ownOrganization, isActive: true),
            CreateEmployee(ownOrganization, isActive: true),
            CreateEmployee(ownOrganization, isActive: false),
            CreateEmployee(otherOrganization, isActive: true));
        await dbContext.SaveChangesAsync();

        var controller = CreateController(dbContext, "CenterManager", ownOrganization);

        var actionResult = await controller.GetHeadcount(null, CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(actionResult);
        var response = Assert.IsType<ReportResponse<EmployeeHeadcountReportDto>>(okResult.Value);
        Assert.Equal(ownOrganization, response.Data.OrganizationId);
        Assert.Equal(2, response.Data.ActiveCount);
        Assert.Equal(1, response.Data.InactiveCount);
        Assert.Equal(3, response.Data.TotalCount);
    }

    [Fact]
    public async Task CenterManager_WithOwnOrganizationFilter_ReturnsOwnOrganizationCounts()
    {
        using var dbContext = CreateDbContext();
        var ownOrganization = Guid.NewGuid();

        dbContext.Employees.AddRange(
            CreateEmployee(ownOrganization, isActive: true),
            CreateEmployee(ownOrganization, isActive: false));
        await dbContext.SaveChangesAsync();

        var controller = CreateController(dbContext, "CenterManager", ownOrganization);

        var actionResult = await controller.GetHeadcount(ownOrganization, CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(actionResult);
        var response = Assert.IsType<ReportResponse<EmployeeHeadcountReportDto>>(okResult.Value);
        Assert.Equal(ownOrganization, response.Data.OrganizationId);
        Assert.Equal(1, response.Data.ActiveCount);
        Assert.Equal(1, response.Data.InactiveCount);
        Assert.Equal(2, response.Data.TotalCount);
    }

    [Fact]
    public async Task CenterManager_RequestingOtherOrganization_ReturnsForbid()
    {
        using var dbContext = CreateDbContext();
        var ownOrganization = Guid.NewGuid();
        var otherOrganization = Guid.NewGuid();

        dbContext.Employees.Add(CreateEmployee(otherOrganization, isActive: true));
        await dbContext.SaveChangesAsync();

        var controller = CreateController(dbContext, "CenterManager", ownOrganization);

        var actionResult = await controller.GetHeadcount(otherOrganization, CancellationToken.None);

        Assert.IsType<ForbidResult>(actionResult);
    }

    [Fact]
    public async Task CenterManager_WithoutOrganizationClaim_ReturnsForbid()
    {
        using var dbContext = CreateDbContext();

        dbContext.Employees.Add(CreateEmployee(Guid.NewGuid(), isActive: true));
        await dbContext.SaveChangesAsync();

        var controller = CreateController(dbContext, "CenterManager");

        var actionResult = await controller.GetHeadcount(null, CancellationToken.None);

        Assert.IsType<ForbidResult>(actionResult);
    }

    [Fact]
    public async Task Headcount_ExcludesSoftDeletedEmployees()
    {
        using var dbContext = CreateDbContext();
        var organization = Guid.NewGuid();

        dbContext.Employees.AddRange(
            CreateEmployee(organization, isActive: true),
            CreateEmployee(organization, isActive: false),
            CreateEmployee(organization, isActive: true, isDeleted: true),
            CreateEmployee(organization, isActive: false, isDeleted: true));
        await dbContext.SaveChangesAsync();

        var controller = CreateController(dbContext, "SystemAdmin");

        var actionResult = await controller.GetHeadcount(organization, CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(actionResult);
        var response = Assert.IsType<ReportResponse<EmployeeHeadcountReportDto>>(okResult.Value);
        Assert.Equal(1, response.Data.ActiveCount);
        Assert.Equal(1, response.Data.InactiveCount);
        Assert.Equal(2, response.Data.TotalCount);
    }

    [Fact]
    public async Task Headcount_ForEmptyOrganization_ReturnsZeroCounts()
    {
        using var dbContext = CreateDbContext();
        await dbContext.SaveChangesAsync();

        var controller = CreateController(dbContext, "SystemAdmin");

        var actionResult = await controller.GetHeadcount(Guid.NewGuid(), CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(actionResult);
        var response = Assert.IsType<ReportResponse<EmployeeHeadcountReportDto>>(okResult.Value);
        Assert.Equal(0, response.Data.ActiveCount);
        Assert.Equal(0, response.Data.InactiveCount);
        Assert.Equal(0, response.Data.TotalCount);
    }

    [Fact]
    public async Task Headcount_ReturnsStandardEnvelope()
    {
        using var dbContext = CreateDbContext();
        var organization = Guid.NewGuid();

        dbContext.Employees.Add(CreateEmployee(organization, isActive: true));
        await dbContext.SaveChangesAsync();

        var beforeUtc = DateTime.UtcNow;
        var controller = CreateController(dbContext, "SystemAdmin");

        var actionResult = await controller.GetHeadcount(organization, CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(actionResult);
        var response = Assert.IsType<ReportResponse<EmployeeHeadcountReportDto>>(okResult.Value);
        Assert.NotNull(response.Data);
        Assert.Equal(TimezoneHelper.IranTimeZoneId, response.TimeZone);
        Assert.Equal(DateTimeKind.Utc, response.GeneratedAtUtc.Kind);
        Assert.InRange(response.GeneratedAtUtc, beforeUtc.AddSeconds(-1), DateTime.UtcNow.AddSeconds(1));
    }
}
