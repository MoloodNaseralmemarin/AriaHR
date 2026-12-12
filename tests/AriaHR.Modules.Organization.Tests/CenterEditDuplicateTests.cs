using System.Security.Claims;
using AriaHR.Modules.Organization.API.Controllers;
using AriaHR.Modules.Organization.Application.DTOs;
using AriaHR.Modules.Organization.Application.UseCases.UpdateCenter;
using AriaHR.Modules.Organization.Application.UseCases.UpdateCenterStatus;
using AriaHR.Modules.Organization.Application.UseCases.UpdateOrganization;
using AriaHR.Modules.Organization.Domain.Entities;
using AriaHR.Modules.Organization.Domain.Enums;
using AriaHR.Modules.Organization.Infrastructure.Persistence;
using AriaHR.Modules.Organization.Infrastructure.Repositories;
using AriaHR.Shared.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AriaHR.Modules.Organization.Tests;

/// <summary>
/// Duplicate validation of the two center edit endpoints:
/// <c>PUT /api/centers/{centerId}</c> (branch) and
/// <c>PUT /api/organizations/{organizationId}</c> (center).
/// </summary>
public class CenterEditDuplicateTests
{
    private static OrganizationDbContext GetInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<OrganizationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        return new OrganizationDbContext(options);
    }

    private static AriaHR.Modules.Organization.Domain.Entities.Organization NewOrganization(
        Guid id,
        string name,
        string code,
        string? phone)
    {
        return new AriaHR.Modules.Organization.Domain.Entities.Organization
        {
            Id = id,
            Name = name,
            Code = code,
            OrganizationType = OrganizationType.Clinic,
            Phone = phone,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };
    }

    private static Branch NewBranch(Guid id, Guid organizationId, string name, string code, string? phone, string? email)
    {
        return new Branch
        {
            Id = id,
            OrganizationId = organizationId,
            Name = name,
            Code = code,
            Phone = phone,
            Email = email,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };
    }

    #region Branch center edit (PUT /api/centers/{centerId})

    [Fact]
    public async Task UpdateCenter_WithoutChangingUniqueFields_Succeeds()
    {
        var db = GetInMemoryDbContext();
        var orgId = Guid.NewGuid();
        var centerId = Guid.NewGuid();
        var otherId = Guid.NewGuid();

        db.Organizations.Add(NewOrganization(orgId, "سازمان", "ORG1", null));
        db.Branches.Add(NewBranch(centerId, orgId, "مرکز اصلی", "C01", "02188888888", "center@aria.ir"));
        db.Branches.Add(NewBranch(otherId, orgId, "مرکز دوم", "C02", "02177777777", "second@aria.ir"));
        await db.SaveChangesAsync();

        var useCase = new UpdateCenterUseCase(new BranchRepository(db));

        var request = new UpdateBranchRequestDto
        {
            Name = "مرکز اصلی",
            Code = "C01",
            Phone = "02188888888",
            Email = "center@aria.ir",
            Address = "آدرس جدید"
        };

        var result = await useCase.ExecuteAsync(centerId, request, Guid.NewGuid(), isSystemAdmin: true, userOrganizationId: null);

        Assert.Equal(centerId, result.Id);
        Assert.Equal("آدرس جدید", result.Address);
    }

    [Fact]
    public async Task UpdateCenter_WithDuplicateName_ThrowsArgumentException()
    {
        var db = GetInMemoryDbContext();
        var orgId = Guid.NewGuid();
        var centerId = Guid.NewGuid();

        db.Branches.Add(NewBranch(centerId, orgId, "مرکز اول", "C01", null, null));
        db.Branches.Add(NewBranch(Guid.NewGuid(), orgId, "مرکز دوم", "C02", null, null));
        await db.SaveChangesAsync();

        var useCase = new UpdateCenterUseCase(new BranchRepository(db));
        var request = new UpdateBranchRequestDto { Name = "  مرکز   دوم ", Code = "C01" };

        var ex = await Assert.ThrowsAnyAsync<ArgumentException>(() =>
            useCase.ExecuteAsync(centerId, request, Guid.NewGuid(), isSystemAdmin: true, userOrganizationId: null));

        Assert.Contains("مرکزی با این نام قبلاً ثبت شده است.", ex.Message);
    }

    [Fact]
    public async Task UpdateCenter_WithDuplicateCode_ThrowsArgumentException()
    {
        var db = GetInMemoryDbContext();
        var orgId = Guid.NewGuid();
        var centerId = Guid.NewGuid();

        db.Branches.Add(NewBranch(centerId, orgId, "مرکز اول", "C01", null, null));
        db.Branches.Add(NewBranch(Guid.NewGuid(), orgId, "مرکز دوم", "c02", null, null));
        await db.SaveChangesAsync();

        var useCase = new UpdateCenterUseCase(new BranchRepository(db));
        var request = new UpdateBranchRequestDto { Name = "مرکز اول", Code = " C02 " };

        var ex = await Assert.ThrowsAnyAsync<ArgumentException>(() =>
            useCase.ExecuteAsync(centerId, request, Guid.NewGuid(), isSystemAdmin: true, userOrganizationId: null));

        Assert.Contains("کدی با این مقدار قبلاً برای مرکز دیگری ثبت شده است.", ex.Message);
    }

    [Fact]
    public async Task UpdateCenter_WithDuplicateNormalizedPhone_ThrowsArgumentException()
    {
        var db = GetInMemoryDbContext();
        var orgId = Guid.NewGuid();
        var centerId = Guid.NewGuid();

        db.Branches.Add(NewBranch(centerId, orgId, "مرکز اول", "C01", "02188888888", null));
        db.Branches.Add(NewBranch(Guid.NewGuid(), orgId, "مرکز دوم", "C02", "021-7777-7777", null));
        await db.SaveChangesAsync();

        var useCase = new UpdateCenterUseCase(new BranchRepository(db));
        var request = new UpdateBranchRequestDto { Name = "مرکز اول", Code = "C01", Phone = "۰۲۱۷۷۷۷۷۷۷۷" };

        var ex = await Assert.ThrowsAnyAsync<ArgumentException>(() =>
            useCase.ExecuteAsync(centerId, request, Guid.NewGuid(), isSystemAdmin: true, userOrganizationId: null));

        Assert.Contains("شماره تماس وارد شده قبلاً برای مرکز دیگری ثبت شده است.", ex.Message);
    }

    [Fact]
    public async Task UpdateCenter_WithDuplicateEmailIgnoringCase_ThrowsArgumentException()
    {
        var db = GetInMemoryDbContext();
        var orgId = Guid.NewGuid();
        var centerId = Guid.NewGuid();

        db.Branches.Add(NewBranch(centerId, orgId, "مرکز اول", "C01", null, "first@aria.ir"));
        db.Branches.Add(NewBranch(Guid.NewGuid(), orgId, "مرکز دوم", "C02", null, "Other@Aria.ir"));
        await db.SaveChangesAsync();

        var useCase = new UpdateCenterUseCase(new BranchRepository(db));
        var request = new UpdateBranchRequestDto { Name = "مرکز اول", Code = "C01", Email = "other@aria.ir" };

        var ex = await Assert.ThrowsAnyAsync<ArgumentException>(() =>
            useCase.ExecuteAsync(centerId, request, Guid.NewGuid(), isSystemAdmin: true, userOrganizationId: null));

        Assert.Contains("ایمیل وارد شده قبلاً برای مرکز دیگری ثبت شده است.", ex.Message);
    }

    [Fact]
    public async Task UpdateCenter_WithSameValuesInAnotherOrganization_Succeeds()
    {
        var db = GetInMemoryDbContext();
        var orgId = Guid.NewGuid();
        var otherOrgId = Guid.NewGuid();
        var centerId = Guid.NewGuid();

        db.Branches.Add(NewBranch(centerId, orgId, "مرکز اول", "C01", "02188888888", null));
        db.Branches.Add(NewBranch(Guid.NewGuid(), otherOrgId, "مرکز دوم", "C02", "02177777777", null));
        await db.SaveChangesAsync();

        var useCase = new UpdateCenterUseCase(new BranchRepository(db));
        var request = new UpdateBranchRequestDto
        {
            Name = "مرکز دوم",
            Code = "C02",
            Phone = "02177777777"
        };

        var result = await useCase.ExecuteAsync(centerId, request, Guid.NewGuid(), isSystemAdmin: true, userOrganizationId: null);

        Assert.Equal("مرکز دوم", result.Name);
    }

    [Fact]
    public async Task UpdateCenter_WhenDuplicateRejected_KeepsStoredValues()
    {
        var db = GetInMemoryDbContext();
        var orgId = Guid.NewGuid();
        var centerId = Guid.NewGuid();

        db.Branches.Add(NewBranch(centerId, orgId, "مرکز اول", "C01", null, null));
        db.Branches.Add(NewBranch(Guid.NewGuid(), orgId, "مرکز دوم", "C02", null, null));
        await db.SaveChangesAsync();

        var useCase = new UpdateCenterUseCase(new BranchRepository(db));
        var request = new UpdateBranchRequestDto { Name = "مرکز دوم", Code = "C99" };

        await Assert.ThrowsAnyAsync<ArgumentException>(() =>
            useCase.ExecuteAsync(centerId, request, Guid.NewGuid(), isSystemAdmin: true, userOrganizationId: null));

        db.ChangeTracker.Clear();
        var stored = await db.Branches.FindAsync(centerId);

        Assert.NotNull(stored);
        Assert.Equal("مرکز اول", stored!.Name);
        Assert.Equal("C01", stored.Code);
    }

    [Fact]
    public async Task UpdateCenter_WhenNotAuthorized_ThrowsUnauthorizedAccessException()
    {
        var db = GetInMemoryDbContext();
        var orgId = Guid.NewGuid();
        var centerId = Guid.NewGuid();

        db.Branches.Add(NewBranch(centerId, orgId, "مرکز اول", "C01", null, null));
        await db.SaveChangesAsync();

        var useCase = new UpdateCenterUseCase(new BranchRepository(db));
        var request = new UpdateBranchRequestDto { Name = "مرکز اول", Code = "C01" };

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            useCase.ExecuteAsync(centerId, request, Guid.NewGuid(), isSystemAdmin: false, userOrganizationId: Guid.NewGuid()));
    }

    #endregion

    #region Organization center edit (PUT /api/organizations/{organizationId})

    [Fact]
    public async Task UpdateOrganization_WithoutChangingUniqueFields_Succeeds()
    {
        var db = GetInMemoryDbContext();
        var orgId = Guid.NewGuid();

        db.Organizations.Add(NewOrganization(orgId, "کلینیک آریا", "ORG-1", "02188888888"));
        db.Organizations.Add(NewOrganization(Guid.NewGuid(), "کلینیک پارس", "ORG-2", "02177777777"));
        await db.SaveChangesAsync();

        var useCase = new UpdateOrganizationUseCase(new OrganizationRepository(db));
        var request = new UpdateOrganizationRequest
        {
            Name = "کلینیک آریا",
            Code = "ORG-1",
            Type = OrganizationType.Clinic,
            Phone = "02188888888",
            Address = "آدرس تازه"
        };

        var result = await useCase.ExecuteAsync(orgId, request, Guid.NewGuid());

        Assert.Equal(orgId, result.Id);
        Assert.Equal("آدرس تازه", result.Address);
    }

    [Fact]
    public async Task UpdateOrganization_WithDuplicateName_ThrowsArgumentException()
    {
        var db = GetInMemoryDbContext();
        var orgId = Guid.NewGuid();

        db.Organizations.Add(NewOrganization(orgId, "کلینیک آریا", "ORG-1", null));
        db.Organizations.Add(NewOrganization(Guid.NewGuid(), "کلینیک پارس", "ORG-2", null));
        await db.SaveChangesAsync();

        var useCase = new UpdateOrganizationUseCase(new OrganizationRepository(db));
        var request = new UpdateOrganizationRequest
        {
            Name = " کلینیک   پارس ",
            Code = "ORG-1",
            Type = OrganizationType.Clinic
        };

        var ex = await Assert.ThrowsAnyAsync<ArgumentException>(() => useCase.ExecuteAsync(orgId, request, Guid.NewGuid()));

        Assert.Contains("مرکزی با این نام قبلاً ثبت شده است.", ex.Message);
    }

    [Fact]
    public async Task UpdateOrganization_WithDuplicateCode_ThrowsArgumentException()
    {
        var db = GetInMemoryDbContext();
        var orgId = Guid.NewGuid();

        db.Organizations.Add(NewOrganization(orgId, "کلینیک آریا", "ORG-1", null));
        db.Organizations.Add(NewOrganization(Guid.NewGuid(), "کلینیک پارس", "ORG-2", null));
        await db.SaveChangesAsync();

        var useCase = new UpdateOrganizationUseCase(new OrganizationRepository(db));
        var request = new UpdateOrganizationRequest
        {
            Name = "کلینیک آریا",
            Code = "org-2",
            Type = OrganizationType.Clinic
        };

        var ex = await Assert.ThrowsAnyAsync<ArgumentException>(() => useCase.ExecuteAsync(orgId, request, Guid.NewGuid()));

        Assert.Contains("کدی با این مقدار قبلاً برای مرکز دیگری ثبت شده است.", ex.Message);
    }

    [Fact]
    public async Task UpdateOrganization_WithDuplicateNormalizedPhone_ThrowsArgumentException()
    {
        var db = GetInMemoryDbContext();
        var orgId = Guid.NewGuid();

        db.Organizations.Add(NewOrganization(orgId, "کلینیک آریا", "ORG-1", "02177777777"));
        db.Organizations.Add(NewOrganization(Guid.NewGuid(), "کلینیک پارس", "ORG-2", "021-8888-8888"));
        await db.SaveChangesAsync();

        var useCase = new UpdateOrganizationUseCase(new OrganizationRepository(db));
        var request = new UpdateOrganizationRequest
        {
            Name = "کلینیک آریا",
            Code = "ORG-1",
            Type = OrganizationType.Clinic,
            Phone = "۰۲۱۸۸۸۸۸۸۸۸"
        };

        var ex = await Assert.ThrowsAnyAsync<ArgumentException>(() => useCase.ExecuteAsync(orgId, request, Guid.NewGuid()));

        Assert.Contains("شماره تماس وارد شده قبلاً برای مرکز دیگری ثبت شده است.", ex.Message);
    }

    [Fact]
    public async Task UpdateOrganization_WithTooLongName_ThrowsArgumentException()
    {
        var db = GetInMemoryDbContext();
        var orgId = Guid.NewGuid();

        db.Organizations.Add(NewOrganization(orgId, "کلینیک آریا", "ORG-1", null));
        await db.SaveChangesAsync();

        var useCase = new UpdateOrganizationUseCase(new OrganizationRepository(db));
        var request = new UpdateOrganizationRequest
        {
            Name = new string('ا', 151),
            Code = "ORG-1",
            Type = OrganizationType.Clinic
        };

        var ex = await Assert.ThrowsAnyAsync<ArgumentException>(() => useCase.ExecuteAsync(orgId, request, Guid.NewGuid()));

        Assert.Contains("نام مرکز نمی‌تواند بیشتر از 150 کاراکتر باشد.", ex.Message);
    }

    [Fact]
    public async Task UpdateOrganization_WhenCenterMissing_ThrowsKeyNotFoundException()
    {
        var db = GetInMemoryDbContext();
        var useCase = new UpdateOrganizationUseCase(new OrganizationRepository(db));

        var request = new UpdateOrganizationRequest
        {
            Name = "کلینیک آریا",
            Code = "ORG-1",
            Type = OrganizationType.Clinic
        };

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            useCase.ExecuteAsync(Guid.NewGuid(), request, Guid.NewGuid()));
    }

    [Fact]
    public async Task UpdateOrganization_WhenDuplicateRejected_KeepsStoredValues()
    {
        var db = GetInMemoryDbContext();
        var orgId = Guid.NewGuid();

        db.Organizations.Add(NewOrganization(orgId, "کلینیک آریا", "ORG-1", null));
        db.Organizations.Add(NewOrganization(Guid.NewGuid(), "کلینیک پارس", "ORG-2", null));
        await db.SaveChangesAsync();

        var useCase = new UpdateOrganizationUseCase(new OrganizationRepository(db));
        var request = new UpdateOrganizationRequest
        {
            Name = "کلینیک پارس",
            Code = "ORG-2",
            Type = OrganizationType.Clinic
        };

        await Assert.ThrowsAnyAsync<ArgumentException>(() => useCase.ExecuteAsync(orgId, request, Guid.NewGuid()));

        db.ChangeTracker.Clear();
        var stored = await db.Organizations.FindAsync(orgId);

        Assert.NotNull(stored);
        Assert.Equal("کلینیک آریا", stored!.Name);
        Assert.Equal("ORG-1", stored.Code);
    }

    #endregion

    #region Controller responses

    private static CentersController CreateCentersController(
        OrganizationDbContext db,
        Guid userId,
        string role,
        Guid? organizationId)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId.ToString()),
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

        var branchRepository = new BranchRepository(db);
        var currentUserService = new CurrentUserService(new HttpContextAccessor { HttpContext = httpContext });

        return new CentersController(
            new UpdateCenterUseCase(branchRepository),
            new UpdateCenterStatusUseCase(branchRepository),
            currentUserService)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };
    }

    [Fact]
    public async Task CentersController_UpdateCenter_WithDuplicateName_ReturnsConflictProblemDetails()
    {
        var db = GetInMemoryDbContext();
        var orgId = Guid.NewGuid();
        var centerId = Guid.NewGuid();

        db.Branches.Add(NewBranch(centerId, orgId, "مرکز اول", "C01", null, null));
        db.Branches.Add(NewBranch(Guid.NewGuid(), orgId, "مرکز دوم", "C02", null, null));
        await db.SaveChangesAsync();

        var controller = CreateCentersController(db, Guid.NewGuid(), "SystemAdmin", null);
        var request = new UpdateBranchRequestDto { Name = "مرکز دوم", Code = "C01" };

        var result = await controller.UpdateCenter(centerId, request, CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal(StatusCodes.Status409Conflict, problem.Status);
        Assert.Contains("مرکزی با این نام قبلاً ثبت شده است.", problem.Detail);
        Assert.DoesNotContain("Parameter", problem.Detail);
    }

    [Fact]
    public async Task CentersController_UpdateCenter_WhenCenterMissing_ReturnsNotFound()
    {
        var db = GetInMemoryDbContext();
        var controller = CreateCentersController(db, Guid.NewGuid(), "SystemAdmin", null);
        var request = new UpdateBranchRequestDto { Name = "مرکز", Code = "C01" };

        var result = await controller.UpdateCenter(Guid.NewGuid(), request, CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result);
        var problem = Assert.IsType<ProblemDetails>(notFound.Value);
        Assert.Equal(StatusCodes.Status404NotFound, problem.Status);
    }

    [Fact]
    public async Task CentersController_UpdateCenter_ForAnotherOrganization_ReturnsForbid()
    {
        var db = GetInMemoryDbContext();
        var orgId = Guid.NewGuid();
        var centerId = Guid.NewGuid();

        db.Branches.Add(NewBranch(centerId, orgId, "مرکز اول", "C01", null, null));
        await db.SaveChangesAsync();

        var controller = CreateCentersController(db, Guid.NewGuid(), "CenterManager", Guid.NewGuid());
        var request = new UpdateBranchRequestDto { Name = "مرکز اول", Code = "C01" };

        var result = await controller.UpdateCenter(centerId, request, CancellationToken.None);

        Assert.IsType<ForbidResult>(result);
    }

    [Fact]
    public async Task CentersController_UpdateCenter_WithInvalidInput_ReturnsBadRequest()
    {
        var db = GetInMemoryDbContext();
        var orgId = Guid.NewGuid();
        var centerId = Guid.NewGuid();

        db.Branches.Add(NewBranch(centerId, orgId, "مرکز اول", "C01", null, null));
        await db.SaveChangesAsync();

        var controller = CreateCentersController(db, Guid.NewGuid(), "SystemAdmin", null);
        var request = new UpdateBranchRequestDto { Name = " ", Code = "C01" };

        var result = await controller.UpdateCenter(centerId, request, CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        var problem = Assert.IsType<ProblemDetails>(badRequest.Value);
        Assert.Equal(StatusCodes.Status400BadRequest, problem.Status);
    }

    [Fact]
    public async Task CentersController_UpdateCenter_WithoutUserClaim_ReturnsUnauthorized()
    {
        var db = GetInMemoryDbContext();
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(Array.Empty<Claim>(), "TestAuth"))
        };

        var branchRepository = new BranchRepository(db);
        var controller = new CentersController(
            new UpdateCenterUseCase(branchRepository),
            new UpdateCenterStatusUseCase(branchRepository),
            new CurrentUserService(new HttpContextAccessor { HttpContext = httpContext }))
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };

        var request = new UpdateBranchRequestDto { Name = "مرکز", Code = "C01" };

        var result = await controller.UpdateCenter(Guid.NewGuid(), request, CancellationToken.None);

        Assert.IsType<UnauthorizedResult>(result);
    }

    #endregion
}
