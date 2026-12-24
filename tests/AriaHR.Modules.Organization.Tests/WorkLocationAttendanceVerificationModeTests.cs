using AriaHR.Modules.Organization.Application.DTOs;
using AriaHR.Modules.Organization.Application.Exceptions;
using AriaHR.Modules.Organization.Application.Options;
using AriaHR.Modules.Organization.Application.Services;
using AriaHR.Modules.Organization.Application.UseCases.CreateWorkLocation;
using AriaHR.Modules.Organization.Application.UseCases.QrCode;
using AriaHR.Modules.Organization.Application.UseCases.UpdateWorkLocation;
using AriaHR.Modules.Organization.Domain.Enums;
using AriaHR.Modules.Organization.Infrastructure.Persistence;
using AriaHR.Modules.Organization.Infrastructure.Repositories;
using AriaHR.Modules.Organization.Infrastructure.Security;
using AriaHR.Shared.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Xunit;

namespace AriaHR.Modules.Organization.Tests;

public class WorkLocationAttendanceVerificationModeTests
{
    private static OrganizationDbContext GetInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<OrganizationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        return new OrganizationDbContext(options);
    }

    private static IOptions<QrCodeOptions> GetOptions() =>
        Options.Create(new QrCodeOptions { SigningKey = "unit-test-signing-key-unit-test-signing-key" });

    private static IQrCodeTokenService GetTokenService(IOptions<QrCodeOptions> options) =>
        new QrCodeTokenService(options, new ConfigurationBuilder().Build());

    private static async Task<Guid> SeedOrganizationAsync(OrganizationDbContext db)
    {
        var orgId = Guid.NewGuid();
        db.Organizations.Add(new Domain.Entities.Organization
        {
            Id = orgId,
            Name = "Mode Test Clinic",
            Code = $"MTC-{Guid.NewGuid():N}",
            OrganizationType = OrganizationType.Clinic,
            IsActive = true
        });

        await db.SaveChangesAsync();
        return orgId;
    }

    private static CreateWorkLocationRequest CreateRequest(
        AttendanceMethod? mode = null,
        bool qrCodeEnabled = true,
        string name = "Main Site")
    {
        return new CreateWorkLocationRequest
        {
            Name = name,
            Latitude = 35.689200m,
            Longitude = 51.389000m,
            AllowedRadiusInMeters = 10m,
            IsActive = true,
            QrCodeMode = QrCodeMode.Static.ToString(),
            QrCodeEnabled = qrCodeEnabled,
            AttendanceVerificationMode = mode.HasValue ? AttendanceVerificationModes.ToApiName(mode.Value) : null
        };
    }

    private static UpdateWorkLocationRequest UpdateRequest(AttendanceMethod? mode = null, string name = "Main Site")
    {
        return new UpdateWorkLocationRequest
        {
            Name = name,
            Latitude = 35.689200m,
            Longitude = 51.389000m,
            AllowedRadiusInMeters = 10m,
            IsActive = true,
            AttendanceVerificationMode = mode.HasValue ? AttendanceVerificationModes.ToApiName(mode.Value) : null
        };
    }

    [Fact]
    public async Task Create_WithGpsOnly_PersistsModeAndDisablesQrCode()
    {
        using var db = GetInMemoryDbContext();
        var orgId = await SeedOrganizationAsync(db);
        var useCase = new CreateWorkLocationUseCase(new WorkLocationRepository(db), GetOptions());

        // The client asks for QR but GPS_ONLY must win: QR scanning is disabled in this mode.
        var result = await useCase.ExecuteAsync(
            CreateRequest(AttendanceMethod.GpsOnly, qrCodeEnabled: true),
            orgId,
            Guid.NewGuid());

        Assert.Equal("GPS_ONLY", result.AttendanceVerificationMode);
        Assert.False(result.QrCodeRequired);
        Assert.False(result.QrCodeEnabled);

        var stored = await db.WorkLocations.SingleAsync(w => w.Id == result.Id);
        Assert.Equal(AttendanceMethod.GpsOnly, stored.AttendanceVerificationMode);
        Assert.False(stored.QrCodeEnabled);
    }

    [Fact]
    public async Task Create_WithQrCodeAndGps_PersistsModeAndEnablesQrCode()
    {
        using var db = GetInMemoryDbContext();
        var orgId = await SeedOrganizationAsync(db);
        var useCase = new CreateWorkLocationUseCase(new WorkLocationRepository(db), GetOptions());

        // The client omits QR but QR_CODE_AND_GPS requires it: the mode owns the switch.
        var result = await useCase.ExecuteAsync(
            CreateRequest(AttendanceMethod.GpsAndQr, qrCodeEnabled: false),
            orgId,
            Guid.NewGuid());

        Assert.Equal("QR_CODE_AND_GPS", result.AttendanceVerificationMode);
        Assert.True(result.QrCodeRequired);
        Assert.True(result.QrCodeEnabled);

        var stored = await db.WorkLocations.SingleAsync(w => w.Id == result.Id);
        Assert.Equal(AttendanceMethod.GpsAndQr, stored.AttendanceVerificationMode);
        Assert.True(stored.QrCodeEnabled);
        Assert.False(string.IsNullOrWhiteSpace(stored.QrCodeIdentifier));
    }

    [Fact]
    public async Task Create_WithoutMode_DefaultsToGpsOnlyWhenQrIsNotRequested()
    {
        using var db = GetInMemoryDbContext();
        var orgId = await SeedOrganizationAsync(db);
        var useCase = new CreateWorkLocationUseCase(new WorkLocationRepository(db), GetOptions());

        var result = await useCase.ExecuteAsync(
            CreateRequest(mode: null, qrCodeEnabled: false),
            orgId,
            Guid.NewGuid());

        Assert.Equal("GPS_ONLY", result.AttendanceVerificationMode);
        Assert.False(result.QrCodeEnabled);
    }

    [Fact]
    public async Task Create_WithoutMode_KeepsLegacyQrBehaviourWhenQrIsRequested()
    {
        using var db = GetInMemoryDbContext();
        var orgId = await SeedOrganizationAsync(db);
        var useCase = new CreateWorkLocationUseCase(new WorkLocationRepository(db), GetOptions());

        var result = await useCase.ExecuteAsync(
            CreateRequest(mode: null, qrCodeEnabled: true),
            orgId,
            Guid.NewGuid());

        Assert.Equal("QR_CODE_AND_GPS", result.AttendanceVerificationMode);
        Assert.True(result.QrCodeEnabled);
    }

    [Theory]
    [InlineData("QR_ONLY")]
    [InlineData("GPS")]
    [InlineData("gps_only_and_qr")]
    public async Task Create_WithUnsupportedMode_IsRejected(string mode)
    {
        using var db = GetInMemoryDbContext();
        var orgId = await SeedOrganizationAsync(db);
        var useCase = new CreateWorkLocationUseCase(new WorkLocationRepository(db), GetOptions());

        var request = CreateRequest();
        request.AttendanceVerificationMode = mode;

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => useCase.ExecuteAsync(request, orgId, Guid.NewGuid()));
        Assert.Contains("روش احراز هویت حضور", ex.Message);
        Assert.Empty(await db.WorkLocations.ToListAsync());
    }

    [Fact]
    public async Task Update_ToQrCodeAndGps_PersistsModeAndEnablesQrCode()
    {
        using var db = GetInMemoryDbContext();
        var orgId = await SeedOrganizationAsync(db);
        var repository = new WorkLocationRepository(db);
        var create = new CreateWorkLocationUseCase(repository, GetOptions());
        var update = new UpdateWorkLocationUseCase(repository, GetOptions());

        var created = await create.ExecuteAsync(
            CreateRequest(AttendanceMethod.GpsOnly, qrCodeEnabled: false),
            orgId,
            Guid.NewGuid());

        Assert.False(created.QrCodeEnabled);

        var updated = await update.ExecuteAsync(
            created.Id,
            UpdateRequest(AttendanceMethod.GpsAndQr),
            Guid.NewGuid(),
            orgId);

        Assert.Equal("QR_CODE_AND_GPS", updated.AttendanceVerificationMode);
        Assert.True(updated.QrCodeRequired);
        Assert.True(updated.QrCodeEnabled);

        var stored = await db.WorkLocations.AsNoTracking().SingleAsync(w => w.Id == created.Id);
        Assert.Equal(AttendanceMethod.GpsAndQr, stored.AttendanceVerificationMode);
        Assert.True(stored.QrCodeEnabled);
    }

    [Fact]
    public async Task Update_ToGpsOnly_DisablesQrCode()
    {
        using var db = GetInMemoryDbContext();
        var orgId = await SeedOrganizationAsync(db);
        var repository = new WorkLocationRepository(db);
        var create = new CreateWorkLocationUseCase(repository, GetOptions());
        var update = new UpdateWorkLocationUseCase(repository, GetOptions());

        var created = await create.ExecuteAsync(
            CreateRequest(AttendanceMethod.GpsAndQr, qrCodeEnabled: true),
            orgId,
            Guid.NewGuid());

        Assert.True(created.QrCodeEnabled);

        var updated = await update.ExecuteAsync(
            created.Id,
            UpdateRequest(AttendanceMethod.GpsOnly),
            Guid.NewGuid(),
            orgId);

        Assert.Equal("GPS_ONLY", updated.AttendanceVerificationMode);
        Assert.False(updated.QrCodeRequired);
        Assert.False(updated.QrCodeEnabled);

        var stored = await db.WorkLocations.AsNoTracking().SingleAsync(w => w.Id == created.Id);
        Assert.Equal(AttendanceMethod.GpsOnly, stored.AttendanceVerificationMode);
        Assert.False(stored.QrCodeEnabled);
    }

    [Fact]
    public async Task Update_WithoutMode_KeepsTheStoredMode()
    {
        using var db = GetInMemoryDbContext();
        var orgId = await SeedOrganizationAsync(db);
        var repository = new WorkLocationRepository(db);
        var create = new CreateWorkLocationUseCase(repository, GetOptions());
        var update = new UpdateWorkLocationUseCase(repository, GetOptions());

        var created = await create.ExecuteAsync(
            CreateRequest(AttendanceMethod.GpsAndQr),
            orgId,
            Guid.NewGuid());

        var updated = await update.ExecuteAsync(
            created.Id,
            UpdateRequest(mode: null, name: "Renamed"),
            Guid.NewGuid(),
            orgId);

        Assert.Equal("Renamed", updated.Name);
        Assert.Equal("QR_CODE_AND_GPS", updated.AttendanceVerificationMode);
        Assert.True(updated.QrCodeEnabled);
    }

    [Fact]
    public async Task Update_WithUnsupportedMode_IsRejectedAndKeepsStoredValue()
    {
        using var db = GetInMemoryDbContext();
        var orgId = await SeedOrganizationAsync(db);
        var repository = new WorkLocationRepository(db);
        var create = new CreateWorkLocationUseCase(repository, GetOptions());
        var update = new UpdateWorkLocationUseCase(repository, GetOptions());

        var created = await create.ExecuteAsync(
            CreateRequest(AttendanceMethod.GpsOnly),
            orgId,
            Guid.NewGuid());

        var request = UpdateRequest();
        request.AttendanceVerificationMode = "QR_ONLY";

        await Assert.ThrowsAsync<ArgumentException>(() =>
            update.ExecuteAsync(created.Id, request, Guid.NewGuid(), orgId));

        var stored = await db.WorkLocations.AsNoTracking().SingleAsync(w => w.Id == created.Id);
        Assert.Equal(AttendanceMethod.GpsOnly, stored.AttendanceVerificationMode);
    }

    [Fact]
    public async Task Update_OneWorkLocation_DoesNotChangeOtherWorkLocations()
    {
        using var db = GetInMemoryDbContext();
        var orgId = await SeedOrganizationAsync(db);
        var repository = new WorkLocationRepository(db);
        var create = new CreateWorkLocationUseCase(repository, GetOptions());
        var update = new UpdateWorkLocationUseCase(repository, GetOptions());

        var first = await create.ExecuteAsync(CreateRequest(AttendanceMethod.GpsOnly, name: "Site A"), orgId, Guid.NewGuid());
        var second = await create.ExecuteAsync(CreateRequest(AttendanceMethod.GpsOnly, name: "Site B"), orgId, Guid.NewGuid());

        await update.ExecuteAsync(second.Id, UpdateRequest(AttendanceMethod.GpsAndQr, "Site B"), Guid.NewGuid(), orgId);

        var firstStored = await db.WorkLocations.AsNoTracking().SingleAsync(w => w.Id == first.Id);
        var secondStored = await db.WorkLocations.AsNoTracking().SingleAsync(w => w.Id == second.Id);

        Assert.Equal(AttendanceMethod.GpsOnly, firstStored.AttendanceVerificationMode);
        Assert.False(firstStored.QrCodeEnabled);
        Assert.Equal(AttendanceMethod.GpsAndQr, secondStored.AttendanceVerificationMode);
        Assert.True(secondStored.QrCodeEnabled);
    }

    [Fact]
    public async Task QrManagement_CannotEnableQrCodeOnGpsOnlyWorkLocation()
    {
        using var db = GetInMemoryDbContext();
        var orgId = await SeedOrganizationAsync(db);
        var repository = new WorkLocationRepository(db);
        var options = GetOptions();
        var create = new CreateWorkLocationUseCase(repository, options);
        var qrManagement = new QrCodeManagementUseCase(
            repository,
            new QrCodeRepository(db),
            GetTokenService(options),
            options);

        var created = await create.ExecuteAsync(
            CreateRequest(AttendanceMethod.GpsOnly, qrCodeEnabled: false),
            orgId,
            Guid.NewGuid());

        var ex = await Assert.ThrowsAsync<QrCodeOperationException>(() =>
            qrManagement.SetEnabledAsync(created.Id, true, Guid.NewGuid(), orgId));

        Assert.Equal("QR_CODE_DISABLED", ex.ErrorCode);
    }

    [Fact]
    public void WorkLocationDto_ExposesTheVerificationMode()
    {
        var dto = new WorkLocationDto
        {
            AttendanceVerificationMode = AttendanceVerificationModes.ToApiName(AttendanceMethod.GpsAndQr),
            QrCodeRequired = true
        };

        Assert.Equal("QR_CODE_AND_GPS", dto.AttendanceVerificationMode);
        Assert.True(dto.QrCodeRequired);
    }

    [Fact]
    public async Task DatabaseDefault_IsAppliedWhenAttendanceModeHasUnsetSentinel()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<OrganizationDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new OrganizationDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var organizationId = await SeedOrganizationAsync(db);
        var workLocation = new AriaHR.Modules.Organization.Domain.Entities.WorkLocation
        {
            OrganizationId = organizationId,
            Name = "Sentinel Test Site",
            Latitude = 35.689200m,
            Longitude = 51.389000m,
            AllowedRadiusInMeters = 25m,
            IsActive = true,
            AttendanceVerificationMode = (AttendanceMethod)0
        };

        db.WorkLocations.Add(workLocation);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var persisted = await db.WorkLocations
            .AsNoTracking()
            .SingleAsync(x => x.Id == workLocation.Id);

        Assert.Equal(AttendanceMethod.GpsOnly, persisted.AttendanceVerificationMode);
    }
}
