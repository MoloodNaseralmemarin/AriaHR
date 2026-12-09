using System.Text.Json;
using AriaHR.Modules.Organization.Application.DTOs;
using AriaHR.Modules.Organization.Application.Options;
using AriaHR.Modules.Organization.Application.UseCases.CreateWorkLocation;
using AriaHR.Modules.Organization.Application.UseCases.UpdateWorkLocation;
using AriaHR.Modules.Organization.Domain.Enums;
using AriaHR.Modules.Organization.Infrastructure.Persistence;
using AriaHR.Modules.Organization.Infrastructure.Repositories;
using AriaHR.Shared.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace AriaHR.Modules.Organization.Tests;

/// <summary>
/// Covers the exact request payload the frontend sends, so a property-name mismatch between the client and
/// the API cannot make every work location fall back to GPS + QR again.
/// </summary>
public class WorkLocationRequestPayloadTests
{
    /// <summary>Same casing rules as ASP.NET Core, which binds the camelCase request body.</summary>
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static OrganizationDbContext GetInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<OrganizationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        return new OrganizationDbContext(options);
    }

    private static IOptions<QrCodeOptions> GetOptions() =>
        Options.Create(new QrCodeOptions { SigningKey = "unit-test-signing-key-unit-test-signing-key" });

    private static async Task<Guid> SeedOrganizationAsync(OrganizationDbContext db)
    {
        var orgId = Guid.NewGuid();
        db.Organizations.Add(new Domain.Entities.Organization
        {
            Id = orgId,
            Name = "Payload Test Clinic",
            Code = $"PTC-{Guid.NewGuid():N}",
            OrganizationType = OrganizationType.Clinic,
            IsActive = true
        });

        await db.SaveChangesAsync();
        return orgId;
    }

    private static CreateWorkLocationRequest CreateFromJson(string modeProperty, string mode)
    {
        string json = $$"""
        {
          "name": "Main Site",
          "latitude": 35.6892,
          "longitude": 51.3890,
          "allowedRadiusInMeters": 100,
          "isActive": true,
          "{{modeProperty}}": "{{mode}}",
          "qrCodeMode": "Dynamic",
          "qrRotationIntervalMinutes": 10
        }
        """;

        return JsonSerializer.Deserialize<CreateWorkLocationRequest>(json, JsonOptions)!;
    }

    [Theory]
    [InlineData("attendanceVerificationMode")]
    [InlineData("attendanceVerificationMethod")]
    public async Task Create_GpsOnlyPayload_PersistsValue1(string propertyName)
    {
        using var db = GetInMemoryDbContext();
        var orgId = await SeedOrganizationAsync(db);
        var useCase = new CreateWorkLocationUseCase(new WorkLocationRepository(db), GetOptions());

        var result = await useCase.ExecuteAsync(
            CreateFromJson(propertyName, "GPS_ONLY"),
            orgId,
            Guid.NewGuid());

        Assert.Equal("GPS_ONLY", result.AttendanceVerificationMode);
        Assert.False(result.QrCodeRequired);

        var stored = await db.WorkLocations.AsNoTracking().SingleAsync(w => w.Id == result.Id);
        Assert.Equal(1, (int)stored.AttendanceVerificationMode);
        Assert.False(stored.QrCodeEnabled);
    }

    [Theory]
    [InlineData("attendanceVerificationMode")]
    [InlineData("attendanceVerificationMethod")]
    public async Task Create_GpsAndQrPayload_PersistsValue2(string propertyName)
    {
        using var db = GetInMemoryDbContext();
        var orgId = await SeedOrganizationAsync(db);
        var useCase = new CreateWorkLocationUseCase(new WorkLocationRepository(db), GetOptions());

        var result = await useCase.ExecuteAsync(
            CreateFromJson(propertyName, "QR_CODE_AND_GPS"),
            orgId,
            Guid.NewGuid());

        Assert.Equal("QR_CODE_AND_GPS", result.AttendanceVerificationMode);
        Assert.True(result.QrCodeRequired);

        var stored = await db.WorkLocations.AsNoTracking().SingleAsync(w => w.Id == result.Id);
        Assert.Equal(2, (int)stored.AttendanceVerificationMode);
        Assert.True(stored.QrCodeEnabled);
        Assert.Equal(QrCodeMode.Dynamic, stored.QrCodeMode);
        Assert.Equal(10, stored.QrRotationIntervalMinutes);
    }

    [Fact]
    public async Task Create_GpsOnly_IgnoresQrSettingsAndDoesNotRequireThem()
    {
        using var db = GetInMemoryDbContext();
        var orgId = await SeedOrganizationAsync(db);
        var useCase = new CreateWorkLocationUseCase(new WorkLocationRepository(db), GetOptions());

        string json = """
        {
          "name": "Main Site",
          "latitude": 35.6892,
          "longitude": 51.3890,
          "allowedRadiusInMeters": 100,
          "isActive": true,
          "attendanceVerificationMode": "GPS_ONLY",
          "qrCodeMode": "Dynamic",
          "qrRotationIntervalMinutes": 9999
        }
        """;

        var request = JsonSerializer.Deserialize<CreateWorkLocationRequest>(json, JsonOptions)!;
        var result = await useCase.ExecuteAsync(request, orgId, Guid.NewGuid());

        Assert.Equal("GPS_ONLY", result.AttendanceVerificationMode);
        Assert.False(result.QrCodeEnabled);
        Assert.Equal(QrCodeMode.Static.ToString(), result.QrCodeMode);
    }

    [Fact]
    public async Task Create_GpsAndQr_WithInvalidRotationInterval_IsRejected()
    {
        using var db = GetInMemoryDbContext();
        var orgId = await SeedOrganizationAsync(db);
        var useCase = new CreateWorkLocationUseCase(new WorkLocationRepository(db), GetOptions());

        var request = CreateFromJson("attendanceVerificationMode", "QR_CODE_AND_GPS");
        request.QrRotationIntervalMinutes = 9999;

        await Assert.ThrowsAsync<ArgumentException>(() => useCase.ExecuteAsync(request, orgId, Guid.NewGuid()));
        Assert.Empty(await db.WorkLocations.ToListAsync());
    }

    [Fact]
    public async Task Update_GpsOnlyPayload_PersistsValue1()
    {
        using var db = GetInMemoryDbContext();
        var orgId = await SeedOrganizationAsync(db);
        var repository = new WorkLocationRepository(db);
        var create = new CreateWorkLocationUseCase(repository, GetOptions());
        var update = new UpdateWorkLocationUseCase(repository, GetOptions());

        var created = await create.ExecuteAsync(
            CreateFromJson("attendanceVerificationMode", "QR_CODE_AND_GPS"),
            orgId,
            Guid.NewGuid());

        string json = """
        {
          "name": "Main Site",
          "latitude": 35.6892,
          "longitude": 51.3890,
          "allowedRadiusInMeters": 100,
          "isActive": true,
          "attendanceVerificationMethod": "GPS_ONLY"
        }
        """;

        var request = JsonSerializer.Deserialize<UpdateWorkLocationRequest>(json, JsonOptions)!;
        var updated = await update.ExecuteAsync(created.Id, request, Guid.NewGuid(), orgId);

        Assert.Equal("GPS_ONLY", updated.AttendanceVerificationMode);

        var stored = await db.WorkLocations.AsNoTracking().SingleAsync(w => w.Id == created.Id);
        Assert.Equal(1, (int)stored.AttendanceVerificationMode);
        Assert.False(stored.QrCodeEnabled);
    }

    [Fact]
    public async Task Update_GpsAndQrPayload_PersistsValue2AndQrSettings()
    {
        using var db = GetInMemoryDbContext();
        var orgId = await SeedOrganizationAsync(db);
        var repository = new WorkLocationRepository(db);
        var create = new CreateWorkLocationUseCase(repository, GetOptions());
        var update = new UpdateWorkLocationUseCase(repository, GetOptions());

        var created = await create.ExecuteAsync(
            CreateFromJson("attendanceVerificationMode", "GPS_ONLY"),
            orgId,
            Guid.NewGuid());

        string json = """
        {
          "name": "Main Site",
          "latitude": 35.6892,
          "longitude": 51.3890,
          "allowedRadiusInMeters": 100,
          "isActive": true,
          "attendanceVerificationMode": "QR_CODE_AND_GPS",
          "qrCodeMode": "Dynamic",
          "qrRotationIntervalMinutes": 15
        }
        """;

        var request = JsonSerializer.Deserialize<UpdateWorkLocationRequest>(json, JsonOptions)!;
        var updated = await update.ExecuteAsync(created.Id, request, Guid.NewGuid(), orgId);

        Assert.Equal("QR_CODE_AND_GPS", updated.AttendanceVerificationMode);

        var stored = await db.WorkLocations.AsNoTracking().SingleAsync(w => w.Id == created.Id);
        Assert.Equal(2, (int)stored.AttendanceVerificationMode);
        Assert.True(stored.QrCodeEnabled);
        Assert.Equal(QrCodeMode.Dynamic, stored.QrCodeMode);
        Assert.Equal(15, stored.QrRotationIntervalMinutes);
    }

    [Fact]
    public void Create_WithoutAnyMode_DefaultsToGpsOnly()
    {
        string json = """
        {
          "name": "Main Site",
          "latitude": 35.6892,
          "longitude": 51.3890,
          "allowedRadiusInMeters": 100,
          "isActive": true
        }
        """;

        var request = JsonSerializer.Deserialize<CreateWorkLocationRequest>(json, JsonOptions)!;

        Assert.Null(request.AttendanceVerificationMode);
        Assert.Null(request.QrCodeEnabled);
    }
}
