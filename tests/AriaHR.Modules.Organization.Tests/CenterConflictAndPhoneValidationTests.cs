using System.Security.Claims;
using AriaHR.Modules.Identity.Domain.Entities;
using AriaHR.Modules.Identity.Infrastructure.Persistence;
using AriaHR.Modules.Identity.Infrastructure.Repositories;
using AriaHR.Modules.Organization.API.Controllers;
using AriaHR.Modules.Organization.Application.DTOs;
using AriaHR.Modules.Organization.Application.Exceptions;
using AriaHR.Modules.Organization.Application.UseCases.CreateOrganization;
using AriaHR.Modules.Organization.Application.UseCases.GetDashboardSummary;
using AriaHR.Modules.Organization.Application.UseCases.GetRecentOrganizations;
using AriaHR.Modules.Organization.Application.UseCases.GetTotalOrganizationsCount;
using AriaHR.Modules.Organization.Application.UseCases.UpdateCenter;
using AriaHR.Modules.Organization.Application.UseCases.UpdateCenterStatus;
using AriaHR.Modules.Organization.Application.UseCases.UpdateOrganization;
using AriaHR.Modules.Organization.Domain.Entities;
using AriaHR.Modules.Organization.Infrastructure.Persistence;
using AriaHR.Modules.Organization.Infrastructure.Repositories;
using AriaHR.Modules.Organization.Infrastructure.Services;
using AriaHR.Shared.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;
using OrganizationEntity = AriaHR.Modules.Organization.Domain.Entities.Organization;
using OrganizationType = AriaHR.Modules.Organization.Domain.Enums.OrganizationType;

namespace AriaHR.Modules.Organization.Tests;

/// <summary>
/// Duplicate detection (409 Conflict) and Iranian phone validation for the
/// center create/update endpoints, plus the "unchanged value" exemption that
/// keeps legacy records editable.
/// </summary>
public class CenterConflictAndPhoneValidationTests
{
    #region Helpers

    private static OrganizationDbContext GetOrganizationDbContext()
    {
        var options = new DbContextOptionsBuilder<OrganizationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        return new OrganizationDbContext(options);
    }

    private static (OrganizationDbContext OrgDb, IdentityDbContext IdentityDb) GetDbContexts()
    {
        var name = Guid.NewGuid().ToString();

        var orgDb = new OrganizationDbContext(
            new DbContextOptionsBuilder<OrganizationDbContext>()
                .UseInMemoryDatabase(databaseName: name)
                .Options);

        var identityDb = new IdentityDbContext(
            new DbContextOptionsBuilder<IdentityDbContext>()
                .UseInMemoryDatabase(databaseName: name)
                .Options);

        identityDb.Roles.AddRange(
            new Role { Id = Guid.NewGuid(), Name = "SystemAdmin", Description = "System Administrator" },
            new Role { Id = Guid.NewGuid(), Name = "CenterManager", Description = "Center Manager" },
            new Role { Id = Guid.NewGuid(), Name = "Employee", Description = "Employee" });
        identityDb.SaveChanges();

        return (orgDb, identityDb);
    }

    private static OrganizationEntity NewOrganization(
        Guid id,
        string name,
        string code,
        string? phone,
        string managerMobile = "09121234567")
    {
        return new OrganizationEntity
        {
            Id = id,
            Name = name,
            Code = code,
            OrganizationType = OrganizationType.Clinic,
            Phone = phone,
            ManagerFirstName = "مدیر",
            ManagerLastName = "مرکز",
            ManagerMobile = managerMobile,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow,
        };
    }

    private static Branch NewBranch(Guid id, Guid organizationId, string name, string code, string? phone)
    {
        return new Branch
        {
            Id = id,
            OrganizationId = organizationId,
            Name = name,
            Code = code,
            Phone = phone,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow,
        };
    }

    private static CreateOrganizationRequest NewCreateRequest(string name = "کلینیک آریا")
    {
        return new CreateOrganizationRequest
        {
            Name = name,
            Code = "ORG-NEW",
            Type = OrganizationType.Clinic,
            Phone = "02112345678",
            Address = "تهران",
            ManagerFirstName = "علی",
            ManagerLastName = "رضایی",
            ManagerMobile = "09121234567",
            ManagerEmail = "manager@aria.ir",
            IsActive = true,
        };
    }

    private static OrganizationsController CreateOrganizationsController(
        OrganizationDbContext orgDb,
        IdentityDbContext identityDb)
    {
        var repository = new OrganizationRepository(orgDb);
        var createUseCase = new CreateOrganizationUseCase(
            new OrganizationManagerIdentityService(orgDb, identityDb));

        var controller = new OrganizationsController(
            createUseCase,
            new GetTotalOrganizationsCountUseCase(repository),
            new GetOrganizationsDashboardSummaryUseCase(new UserRepository(identityDb)),
            new GetRecentOrganizationsUseCase(repository),
            getOrganizationByIdUseCase: null,
            getOrganizationsUseCase: null,
            currentUserService: null,
            updateOrganizationUseCase: new UpdateOrganizationUseCase(repository))
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        new[]
                        {
                            new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
                            new Claim(ClaimTypes.Role, "SystemAdmin"),
                        },
                        "TestAuth")),
                },
            },
        };

        return controller;
    }

    private static CentersController CreateCentersController(OrganizationDbContext orgDb)
    {
        var repository = new BranchRepository(orgDb);
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
                    new Claim(ClaimTypes.Role, "SystemAdmin"),
                },
                "TestAuth")),
        };

        return new CentersController(
            new UpdateCenterUseCase(repository),
            new UpdateCenterStatusUseCase(repository),
            new CurrentUserService(new HttpContextAccessor { HttpContext = httpContext }))
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };
    }

    #endregion

    #region Duplicate detection (unit)

    [Fact]
    public async Task Create_DuplicateName_ThrowsDuplicateCenterExceptionForNameField()
    {
        var (orgDb, identityDb) = GetDbContexts();
        orgDb.Organizations.Add(NewOrganization(Guid.NewGuid(), "کلینیک آریا", "ORG-1", null));
        await orgDb.SaveChangesAsync();

        var useCase = new CreateOrganizationUseCase(new OrganizationManagerIdentityService(orgDb, identityDb));

        var ex = await Assert.ThrowsAsync<DuplicateCenterException>(() =>
            useCase.ExecuteAsync(NewCreateRequest("  کلینیک   آریا "), Guid.NewGuid()));

        Assert.Equal("Name", ex.FieldName);
        Assert.Contains("مرکزی با این نام قبلاً ثبت شده است.", ex.Message);
    }

    [Fact]
    public async Task Create_DuplicateCode_ThrowsDuplicateCenterExceptionForCodeField()
    {
        var (orgDb, identityDb) = GetDbContexts();
        orgDb.Organizations.Add(NewOrganization(Guid.NewGuid(), "کلینیک آریا", "ORG-1", null));
        await orgDb.SaveChangesAsync();

        var useCase = new CreateOrganizationUseCase(new OrganizationManagerIdentityService(orgDb, identityDb));
        var request = NewCreateRequest("کلینیک پارس");
        request.Code = " org-1 ";

        var ex = await Assert.ThrowsAsync<DuplicateCenterException>(() =>
            useCase.ExecuteAsync(request, Guid.NewGuid()));

        Assert.Equal("Code", ex.FieldName);
    }

    [Fact]
    public async Task Create_DuplicateLandlineWithPersianDigits_ThrowsDuplicateCenterExceptionForPhoneField()
    {
        var (orgDb, identityDb) = GetDbContexts();
        orgDb.Organizations.Add(NewOrganization(Guid.NewGuid(), "کلینیک آریا", "ORG-1", "02112345678"));
        await orgDb.SaveChangesAsync();

        var useCase = new CreateOrganizationUseCase(new OrganizationManagerIdentityService(orgDb, identityDb));
        var request = NewCreateRequest("کلینیک پارس");
        request.Phone = "۰۲۱-۱۲۳۴-۵۶۷۸";

        var ex = await Assert.ThrowsAsync<DuplicateCenterException>(() =>
            useCase.ExecuteAsync(request, Guid.NewGuid()));

        Assert.Equal("Phone", ex.FieldName);
    }

    [Fact]
    public async Task Create_DuplicateManagerMobile_ThrowsDuplicateCenterExceptionForMobileField()
    {
        var (orgDb, identityDb) = GetDbContexts();
        var existingUser = new User
        {
            Id = Guid.NewGuid(),
            FirstName = "کاربر",
            LastName = "موجود",
            PhoneNumber = "09121234567",
            Email = "existing@aria.ir",
            OrganizationId = Guid.NewGuid(),
            IsActive = true,
        };
        identityDb.Users.Add(existingUser);
        await identityDb.SaveChangesAsync();

        var useCase = new CreateOrganizationUseCase(new OrganizationManagerIdentityService(orgDb, identityDb));
        var request = NewCreateRequest("کلینیک پارس");
        request.ManagerMobile = "۰۹۱۲۱۲۳۴۵۶۷";

        var ex = await Assert.ThrowsAsync<DuplicateCenterException>(() =>
            useCase.ExecuteAsync(request, Guid.NewGuid()));

        Assert.Equal("ManagerMobile", ex.FieldName);
    }

    #endregion

    #region Phone validation (unit)

    [Theory]
    [InlineData("09121234567", true)]
    [InlineData("۰۹۱۲۱۲۳۴۵۶۷", true)]
    [InlineData("+989121234567", true)]
    [InlineData("0912123456", false)]
    [InlineData("091212345678", false)]
    [InlineData("0812123456", false)]
    public async Task Create_ValidatesMobileFormat(string mobile, bool expectedSuccess)
    {
        var (orgDb, identityDb) = GetDbContexts();
        var useCase = new CreateOrganizationUseCase(new OrganizationManagerIdentityService(orgDb, identityDb));
        var request = NewCreateRequest();
        request.ManagerMobile = mobile;

        if (expectedSuccess)
        {
            var result = await useCase.ExecuteAsync(request, Guid.NewGuid());
            Assert.Equal("09121234567", result.ManagerMobile);
            return;
        }

        var ex = await Assert.ThrowsAsync<ArgumentException>(() =>
            useCase.ExecuteAsync(request, Guid.NewGuid()));
        Assert.Contains("شماره موبایل مدیر باید ۱۱ رقم و با ۰۹ شروع شود.", ex.Message);
    }

    [Theory]
    [InlineData("02112345678", true)]
    [InlineData("0211234567", true)]
    [InlineData("۰۲۱-۱۲۳۴-۵۶۷۸", true)]
    [InlineData("021123456789", false)]
    [InlineData("12345678", false)]
    public async Task Create_ValidatesLandlineFormat(string phone, bool expectedSuccess)
    {
        var (orgDb, identityDb) = GetDbContexts();
        var useCase = new CreateOrganizationUseCase(new OrganizationManagerIdentityService(orgDb, identityDb));
        var request = NewCreateRequest();
        request.Phone = phone;

        if (expectedSuccess)
        {
            var result = await useCase.ExecuteAsync(request, Guid.NewGuid());
            Assert.False(string.IsNullOrWhiteSpace(result.Phone));
            return;
        }

        var ex = await Assert.ThrowsAsync<ArgumentException>(() =>
            useCase.ExecuteAsync(request, Guid.NewGuid()));
        Assert.Contains("شماره تماس مرکز باید", ex.Message);
    }

    [Fact]
    public async Task UpdateOrganization_KeepsStoredLegacyPhoneWithoutRejectingTheEdit()
    {
        var db = GetOrganizationDbContext();
        var orgId = Guid.NewGuid();

        // A legacy row whose stored phone does not match the current format.
        db.Organizations.Add(NewOrganization(orgId, "کلینیک قدیمی", "OLD-1", "12345"));
        await db.SaveChangesAsync();

        var useCase = new UpdateOrganizationUseCase(new OrganizationRepository(db));

        var result = await useCase.ExecuteAsync(
            orgId,
            new UpdateOrganizationRequest
            {
                Name = "کلینیک قدیمی",
                Code = "OLD-1",
                Type = OrganizationType.Clinic,
                Phone = "12345",
                Address = "آدرس تازه",
            },
            Guid.NewGuid());

        Assert.Equal("آدرس تازه", result.Address);
    }

    [Fact]
    public async Task UpdateOrganization_WithInvalidNewLandline_ThrowsArgumentException()
    {
        var db = GetOrganizationDbContext();
        var orgId = Guid.NewGuid();
        db.Organizations.Add(NewOrganization(orgId, "کلینیک آریا", "ORG-1", "02112345678"));
        await db.SaveChangesAsync();

        var useCase = new UpdateOrganizationUseCase(new OrganizationRepository(db));

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => useCase.ExecuteAsync(
            orgId,
            new UpdateOrganizationRequest
            {
                Name = "کلینیک آریا",
                Code = "ORG-1",
                Type = OrganizationType.Clinic,
                Phone = "123",
            },
            Guid.NewGuid()));

        Assert.IsNotType<DuplicateCenterException>(ex);
        Assert.Contains("شماره تماس مرکز باید", ex.Message);
    }

    [Fact]
    public async Task UpdateCenter_WithUnchangedUniqueValues_Succeeds()
    {
        var db = GetOrganizationDbContext();
        var orgId = Guid.NewGuid();
        var centerId = Guid.NewGuid();

        db.Branches.Add(NewBranch(centerId, orgId, "مرکز اصلی", "C01", "02112345678"));
        await db.SaveChangesAsync();

        var useCase = new UpdateCenterUseCase(new BranchRepository(db));

        var result = await useCase.ExecuteAsync(
            centerId,
            new UpdateBranchRequestDto { Name = "مرکز اصلی", Code = "C01", Phone = "۰۲۱۱۲۳۴۵۶۷۸" },
            Guid.NewGuid(),
            isSystemAdmin: true,
            userOrganizationId: null);

        Assert.Equal("02112345678", result.Phone);
    }

    #endregion

    #region Controllers (integration)

    [Fact]
    public async Task Controller_Create_DuplicateName_Returns409WithParseableErrors()
    {
        var (orgDb, identityDb) = GetDbContexts();
        orgDb.Organizations.Add(NewOrganization(Guid.NewGuid(), "کلینیک آریا", "ORG-1", null));
        await orgDb.SaveChangesAsync();

        var controller = CreateOrganizationsController(orgDb, identityDb);
        var request = NewCreateRequest("کلینیک آریا");
        request.Code = "ORG-2";
        request.ManagerMobile = "09351234567";
        request.ManagerEmail = "second@aria.ir";

        var result = await controller.Create(request, CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result);
        Assert.Equal(StatusCodes.Status409Conflict, conflict.StatusCode);

        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal(StatusCodes.Status409Conflict, problem.Status);
        Assert.Equal("مرکزی با این نام قبلاً ثبت شده است.", problem.Detail);

        var errors = Assert.IsType<Dictionary<string, string[]>>(problem.Extensions["errors"]);
        Assert.True(errors.ContainsKey("Name"));
        Assert.Equal("مرکزی با این نام قبلاً ثبت شده است.", errors["Name"][0]);
    }

    [Fact]
    public async Task Controller_Create_DuplicateResponse_HidesTechnicalDetails()
    {
        var (orgDb, identityDb) = GetDbContexts();
        orgDb.Organizations.Add(NewOrganization(Guid.NewGuid(), "کلینیک آریا", "ORG-1", null));
        await orgDb.SaveChangesAsync();

        var controller = CreateOrganizationsController(orgDb, identityDb);
        var request = NewCreateRequest("کلینیک آریا");
        request.Code = "ORG-2";
        request.ManagerMobile = "09351234567";
        request.ManagerEmail = "second@aria.ir";

        var result = await controller.Create(request, CancellationToken.None);
        var problem = Assert.IsType<ProblemDetails>(Assert.IsType<ConflictObjectResult>(result).Value);
        var text = $"{problem.Title} {problem.Detail}";

        Assert.DoesNotContain("Parameter", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("SqlException", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("IX_", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("   at ", text);
        Assert.DoesNotContain("Microsoft.", text);
    }

    [Fact]
    public async Task Controller_Create_InvalidMobile_Returns400WithPersianMessage()
    {
        var (orgDb, identityDb) = GetDbContexts();
        var controller = CreateOrganizationsController(orgDb, identityDb);
        var request = NewCreateRequest();
        request.ManagerMobile = "0912123456";

        var result = await controller.Create(request, CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal(StatusCodes.Status400BadRequest, badRequest.StatusCode);

        var problem = Assert.IsType<ProblemDetails>(badRequest.Value);
        Assert.Equal("شماره موبایل مدیر باید ۱۱ رقم و با ۰۹ شروع شود.", problem.Detail);
        Assert.DoesNotContain("Parameter", problem.Detail);
    }

    [Fact]
    public async Task Controller_UpdateOrganization_DuplicateCode_Returns409()
    {
        var (orgDb, identityDb) = GetDbContexts();
        var orgId = Guid.NewGuid();
        orgDb.Organizations.Add(NewOrganization(orgId, "کلینیک آریا", "ORG-1", "02112345678"));
        orgDb.Organizations.Add(NewOrganization(Guid.NewGuid(), "کلینیک پارس", "ORG-2", "02112345679"));
        await orgDb.SaveChangesAsync();

        var controller = CreateOrganizationsController(orgDb, identityDb);

        var result = await controller.UpdateOrganization(
            orgId,
            new UpdateOrganizationRequest
            {
                Name = "کلینیک آریا",
                Code = "ORG-2",
                Type = OrganizationType.Clinic,
            },
            CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal(StatusCodes.Status409Conflict, problem.Status);

        var errors = Assert.IsType<Dictionary<string, string[]>>(problem.Extensions["errors"]);
        Assert.True(errors.ContainsKey("Code"));
    }

    [Fact]
    public async Task Controller_UpdateCenter_DuplicatePhone_Returns409()
    {
        var db = GetOrganizationDbContext();
        var orgId = Guid.NewGuid();
        var centerId = Guid.NewGuid();

        db.Branches.Add(NewBranch(centerId, orgId, "مرکز اول", "C01", "02112345678"));
        db.Branches.Add(NewBranch(Guid.NewGuid(), orgId, "مرکز دوم", "C02", "02112345679"));
        await db.SaveChangesAsync();

        var controller = CreateCentersController(db);

        var result = await controller.UpdateCenter(
            centerId,
            new UpdateBranchRequestDto { Name = "مرکز اول", Code = "C01", Phone = "۰۲۱۱۲۳۴۵۶۷۹" },
            CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal(StatusCodes.Status409Conflict, problem.Status);

        var errors = Assert.IsType<Dictionary<string, string[]>>(problem.Extensions["errors"]);
        Assert.True(errors.ContainsKey("Phone"));
    }

    [Fact]
    public async Task Controller_UpdateCenter_InvalidLandline_Returns400()
    {
        var db = GetOrganizationDbContext();
        var orgId = Guid.NewGuid();
        var centerId = Guid.NewGuid();

        db.Branches.Add(NewBranch(centerId, orgId, "مرکز اول", "C01", "02112345678"));
        await db.SaveChangesAsync();

        var controller = CreateCentersController(db);

        var result = await controller.UpdateCenter(
            centerId,
            new UpdateBranchRequestDto { Name = "مرکز اول", Code = "C01", Phone = "021123456789" },
            CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        var problem = Assert.IsType<ProblemDetails>(badRequest.Value);
        Assert.Contains("شماره تماس مرکز باید", problem.Detail);
    }

    #endregion
}
