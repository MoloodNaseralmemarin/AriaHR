using AriaHR.Modules.Identity.Domain.Entities;
using AriaHR.Modules.Identity.Infrastructure.Persistence;
using AriaHR.Modules.Organization.Application.DTOs;
using AriaHR.Modules.Organization.Application.Services;
using AriaHR.Modules.Organization.Application.UseCases.CenterAttendanceMethod;
using AriaHR.Modules.Organization.Application.UseCases.CreateOrganization;
using AriaHR.Modules.Organization.Application.UseCases.UpdateOrganizationStatus;
using AriaHR.Modules.Organization.Domain.Enums;
using AriaHR.Modules.Organization.Infrastructure.Persistence;
using AriaHR.Modules.Organization.Infrastructure.Repositories;
using AriaHR.Modules.Organization.Infrastructure.Services;
using AriaHR.Shared.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;
using OrganizationEntity = AriaHR.Modules.Organization.Domain.Entities.Organization;
using OrganizationType = AriaHR.Modules.Organization.Domain.Enums.OrganizationType;
using WorkLocationEntity = AriaHR.Modules.Organization.Domain.Entities.WorkLocation;

namespace AriaHR.Modules.Organization.Tests;

public class CenterAttendanceMethodTests
{
    private static OrganizationDbContext GetDbContext()
    {
        var options = new DbContextOptionsBuilder<OrganizationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        return new OrganizationDbContext(options);
    }

    private static (OrganizationDbContext orgDb, IdentityDbContext identityDb) GetInMemoryDbContexts()
    {
        string dbName = Guid.NewGuid().ToString();

        var orgDb = new OrganizationDbContext(
            new DbContextOptionsBuilder<OrganizationDbContext>().UseInMemoryDatabase(dbName).Options);

        var identityDb = new IdentityDbContext(
            new DbContextOptionsBuilder<IdentityDbContext>().UseInMemoryDatabase(dbName).Options);

        identityDb.Roles.AddRange(
            new Role { Id = Guid.NewGuid(), Name = "SystemAdmin", Description = "System Administrator" },
            new Role { Id = Guid.NewGuid(), Name = "CenterManager", Description = "Center Manager" },
            new Role { Id = Guid.NewGuid(), Name = "Employee", Description = "Employee" });
        identityDb.SaveChanges();

        return (orgDb, identityDb);
    }

    private static OrganizationEntity CreateCenter(AttendanceMethod method, Guid? id = null)
    {
        return new OrganizationEntity
        {
            Id = id ?? Guid.NewGuid(),
            Name = $"Center-{Guid.NewGuid():N}",
            Code = $"C-{Guid.NewGuid():N}",
            OrganizationType = OrganizationType.Clinic,
            AttendanceMethod = method,
            IsActive = true
        };
    }

    private static WorkLocationEntity CreateWorkLocation(Guid organizationId, bool qrEnabled)
    {
        return new WorkLocationEntity
        {
            Id = Guid.NewGuid(),
            OrganizationId = organizationId,
            Name = "Main Site",
            Latitude = 35.6892m,
            Longitude = 51.3890m,
            AllowedRadiusInMeters = 100m,
            IsActive = true,
            QrCodeMode = QrCodeMode.Static,
            QrCodeIdentifier = $"identifier-{Guid.NewGuid():N}",
            QrCodeEnabled = qrEnabled
        };
    }

    private sealed class EmptyLoginLookup : IOrganizationLoginLookupService
    {
        public Task<IReadOnlyDictionary<string, ManagerLoginState>> GetManagerLoginStatesAsync(
            IEnumerable<string> phoneNumbers,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyDictionary<string, ManagerLoginState>>(
                new Dictionary<string, ManagerLoginState>());
        }
    }

    [Fact]
    public void CreateOrganizationRequest_HasNoAttendanceMethodProperty()
    {
        // The System Admin must not configure the attendance method of a center: the method is
        // chosen per work location by the center manager.
        Assert.Null(typeof(CreateOrganizationRequest).GetProperty("AttendanceMethod"));
    }

    [Fact]
    public async Task CreateOrganization_DoesNotRequireOrChangeAttendanceMethod()
    {
        var (orgDb, identityDb) = GetInMemoryDbContexts();
        var useCase = new CreateOrganizationUseCase(new OrganizationManagerIdentityService(orgDb, identityDb));

        var result = await useCase.ExecuteAsync(new CreateOrganizationRequest
        {
            Name = "کلینیک آریا",
            Code = "ARIA-01",
            Type = OrganizationType.Clinic,
            ManagerFirstName = "علی",
            ManagerLastName = "احمدی",
            ManagerMobile = "09121234567",
            ManagerEmail = "manager@aria.test"
        }, Guid.NewGuid());

        var stored = await orgDb.Organizations.AsNoTracking().SingleAsync(o => o.Id == result.Id);
        Assert.True(Enum.IsDefined(typeof(AttendanceMethod), stored.AttendanceMethod));
        Assert.Equal(AttendanceMethod.GpsAndQr, stored.AttendanceMethod);
    }

    [Fact]
    public async Task CreateOrganization_DefaultsToGpsAndQr_ToPreserveExistingBehaviour()
    {
        var (orgDb, identityDb) = GetInMemoryDbContexts();
        var useCase = new CreateOrganizationUseCase(new OrganizationManagerIdentityService(orgDb, identityDb));

        var result = await useCase.ExecuteAsync(new CreateOrganizationRequest
        {
            Name = "مرکز پیش‌فرض",
            Code = "DEF-01",
            Type = OrganizationType.Clinic,
            ManagerFirstName = "سارا",
            ManagerLastName = "کریمی",
            ManagerMobile = "09121234568",
            ManagerEmail = "manager2@aria.test"
        }, Guid.NewGuid());

        Assert.Equal(AttendanceMethod.GpsAndQr, result.AttendanceMethod);
    }

    [Fact]
    public void CreateOrganization_JsonBodyWithAttendanceMethod_IsIgnoredSafely()
    {
        const string json = "{\"name\":\"C\",\"code\":\"C-1\",\"attendanceMethod\":1}";

        var request = System.Text.Json.JsonSerializer.Deserialize<CreateOrganizationRequest>(
            json,
            new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        Assert.NotNull(request);
        Assert.Equal("C", request!.Name);
        Assert.Null(typeof(CreateOrganizationRequest).GetProperty("AttendanceMethod"));
    }

    [Fact]
    public async Task UpdateMethod_ToGpsAndQr_WithoutQrReadyWorkLocation_IsRejectedAndKeepsStoredValue()
    {
        var db = GetDbContext();
        var center = CreateCenter(AttendanceMethod.GpsOnly);
        db.Organizations.Add(center);
        await db.SaveChangesAsync();

        var useCase = new CenterAttendanceMethodUseCase(
            new OrganizationRepository(db),
            new WorkLocationRepository(db));

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => useCase.UpdateAsync(
            center.Id,
            AttendanceMethod.GpsAndQr,
            isSystemAdmin: true,
            userOrganizationId: null));

        Assert.Contains("محل کار فعال", ex.Message);

        var stored = await db.Organizations.AsNoTracking().SingleAsync(o => o.Id == center.Id);
        Assert.Equal(AttendanceMethod.GpsOnly, stored.AttendanceMethod);
    }

    [Fact]
    public async Task UpdateMethod_ToGpsAndQr_WithQrReadyWorkLocation_IsPersisted()
    {
        var db = GetDbContext();
        var center = CreateCenter(AttendanceMethod.GpsOnly);
        db.Organizations.Add(center);
        db.WorkLocations.Add(CreateWorkLocation(center.Id, qrEnabled: true));
        await db.SaveChangesAsync();

        var useCase = new CenterAttendanceMethodUseCase(
            new OrganizationRepository(db),
            new WorkLocationRepository(db));

        var updated = await useCase.UpdateAsync(center.Id, AttendanceMethod.GpsAndQr, isSystemAdmin: true, userOrganizationId: null);

        Assert.Equal(AttendanceMethod.GpsAndQr, updated.AttendanceMethod);

        // A fresh read (as the edit form would do) must return the persisted value.
        var reloaded = await useCase.GetAsync(center.Id, isSystemAdmin: true, userOrganizationId: null);
        Assert.Equal(AttendanceMethod.GpsAndQr, reloaded.AttendanceMethod);
    }

    [Fact]
    public async Task UpdateMethod_ToGpsOnly_DoesNotRequireQrConfiguration()
    {
        var db = GetDbContext();
        var center = CreateCenter(AttendanceMethod.GpsAndQr);
        db.Organizations.Add(center);
        await db.SaveChangesAsync();

        var useCase = new CenterAttendanceMethodUseCase(
            new OrganizationRepository(db),
            new WorkLocationRepository(db));

        var updated = await useCase.UpdateAsync(center.Id, AttendanceMethod.GpsOnly, isSystemAdmin: true, userOrganizationId: null);

        Assert.Equal(AttendanceMethod.GpsOnly, updated.AttendanceMethod);
    }

    [Fact]
    public async Task UpdateMethod_WithUnsupportedMethod_IsRejected()
    {
        var db = GetDbContext();
        var center = CreateCenter(AttendanceMethod.GpsOnly);
        db.Organizations.Add(center);
        await db.SaveChangesAsync();

        var useCase = new CenterAttendanceMethodUseCase(
            new OrganizationRepository(db),
            new WorkLocationRepository(db));

        await Assert.ThrowsAsync<ArgumentException>(() =>
            useCase.UpdateAsync(center.Id, (AttendanceMethod)99, isSystemAdmin: true, userOrganizationId: null));
    }

    [Fact]
    public async Task UpdateMethod_ByAnotherCenterManager_IsRejected()
    {
        var db = GetDbContext();
        var center = CreateCenter(AttendanceMethod.GpsOnly);
        db.Organizations.Add(center);
        await db.SaveChangesAsync();

        var useCase = new CenterAttendanceMethodUseCase(
            new OrganizationRepository(db),
            new WorkLocationRepository(db));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => useCase.UpdateAsync(
            center.Id,
            AttendanceMethod.GpsOnly,
            isSystemAdmin: false,
            userOrganizationId: Guid.NewGuid()));
    }

    [Fact]
    public async Task UpdateMethod_ForUnknownCenter_ThrowsNotFound()
    {
        var db = GetDbContext();

        var useCase = new CenterAttendanceMethodUseCase(
            new OrganizationRepository(db),
            new WorkLocationRepository(db));

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            useCase.UpdateAsync(Guid.NewGuid(), AttendanceMethod.GpsOnly, isSystemAdmin: true, userOrganizationId: null));
    }

    [Fact]
    public async Task ActivatingCenter_WithQrRequiredWorkLocationWithoutQrConfiguration_IsRejected()
    {
        var db = GetDbContext();
        var center = CreateCenter(AttendanceMethod.GpsOnly);
        center.IsActive = false;

        // The legacy center-level value must not matter: the work location requires QR and cannot produce it.
        var location = CreateWorkLocation(center.Id, qrEnabled: false);
        location.AttendanceVerificationMode = AttendanceMethod.GpsAndQr;

        db.Organizations.Add(center);
        db.WorkLocations.Add(location);
        await db.SaveChangesAsync();

        var useCase = new UpdateOrganizationStatusUseCase(
            new OrganizationRepository(db),
            new EmptyLoginLookup(),
            new WorkLocationRepository(db));

        await Assert.ThrowsAsync<ArgumentException>(() =>
            useCase.ExecuteAsync(center.Id, new CenterStatusUpdateRequestDto { IsActive = true }, Guid.NewGuid()));

        var stored = await db.Organizations.AsNoTracking().SingleAsync(o => o.Id == center.Id);
        Assert.False(stored.IsActive);
    }

    [Fact]
    public async Task ActivatingCenter_WhoseWorkLocationsUseGpsOnly_IsAllowed()
    {
        var db = GetDbContext();
        var center = CreateCenter(AttendanceMethod.GpsAndQr);
        center.IsActive = false;

        // No active work location requires QR, so the legacy GPS + QR center value must not block activation.
        var location = CreateWorkLocation(center.Id, qrEnabled: false);
        location.AttendanceVerificationMode = AttendanceMethod.GpsOnly;

        db.Organizations.Add(center);
        db.WorkLocations.Add(location);
        await db.SaveChangesAsync();

        var useCase = new UpdateOrganizationStatusUseCase(
            new OrganizationRepository(db),
            new EmptyLoginLookup(),
            new WorkLocationRepository(db));

        var result = await useCase.ExecuteAsync(
            center.Id,
            new CenterStatusUpdateRequestDto { IsActive = true },
            Guid.NewGuid());

        Assert.True(result.IsActive);
    }

    [Fact]
    public async Task ActivatingGpsOnlyCenter_WithoutWorkLocation_IsAllowed()
    {
        var db = GetDbContext();
        var center = CreateCenter(AttendanceMethod.GpsOnly);
        center.IsActive = false;
        db.Organizations.Add(center);
        await db.SaveChangesAsync();

        var useCase = new UpdateOrganizationStatusUseCase(
            new OrganizationRepository(db),
            new EmptyLoginLookup(),
            new WorkLocationRepository(db));

        var result = await useCase.ExecuteAsync(center.Id, new CenterStatusUpdateRequestDto { IsActive = true }, Guid.NewGuid());

        Assert.True(result.IsActive);
        Assert.Equal(AttendanceMethod.GpsOnly, result.AttendanceMethod);
    }
}
