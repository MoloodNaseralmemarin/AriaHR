using AriaHR.Modules.Attendance.Application;
using AriaHR.Modules.Attendance.Application.Authentication;
using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.Exceptions;
using AriaHR.Modules.Attendance.Application.UseCases;
using AriaHR.Modules.Attendance.Infrastructure.Persistence;
using AriaHR.Modules.Attendance.Infrastructure.Repositories;
using AriaHR.Shared.Enums;
using AriaHR.Shared.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AriaHR.Modules.Attendance.Tests;

/// <summary>
/// Covers the center-level attendance authentication rules: GPS_ONLY never accepts QR
/// authentication, GPS_AND_QR accepts neither factor on its own, and check-in and check-out follow
/// exactly the same rules.
/// </summary>
public class AttendanceMethodAuthenticationTests
{
    private const decimal WorkLocationLatitude = 35.689200m;
    private const decimal WorkLocationLongitude = 51.389000m;
    private const decimal AllowedRadiusMeters = 20m;

    private const double MetersPerDegreeLatitude = 6_371_000d * Math.PI / 180d;

    private static decimal LatitudeOffsetFor(double distanceMeters)
        => (decimal)(distanceMeters / MetersPerDegreeLatitude);

    private static decimal LatitudeAt(double distanceMeters)
        => WorkLocationLatitude + LatitudeOffsetFor(distanceMeters);

    private sealed class Harness : IDisposable
    {
        public required AttendanceDbContext Db { get; init; }
        public required AttendanceRecordRepository Repository { get; init; }
        public required FakeEmployee FakeEmployee { get; init; }
        public required FakeWorkLocation FakeWorkLocation { get; init; }
        public required FakeOrganizationLookupService OrganizationLookup { get; init; }
        public required CheckInUseCase CheckIn { get; init; }
        public required CheckOutUseCase CheckOut { get; init; }
        public required ScanAttendanceUseCase Scan { get; init; }

        public void Dispose() => Db.Dispose();
    }

    private static Harness CreateHarness(
        AttendanceMethod method = AttendanceMethod.GpsAndQr,
        Guid? knownOrganizationId = null)
    {
        var db = new AttendanceDbContext(new DbContextOptionsBuilder<AttendanceDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

        var repository = new AttendanceRecordRepository(db);
        var currentUser = new FakeCurrentUser();
        var employee = new FakeEmployee { OrganizationId = currentUser.OrganizationId!.Value };
        var workLocation = new FakeWorkLocation { OrganizationId = employee.OrganizationId };
        var organizationLookup = new FakeOrganizationLookupService(method)
        {
            KnownOrganizationId = knownOrganizationId
        };

        var authentication = AttendanceAuthenticationTestFactory.Create(workLocation, organizationLookup);

        return new Harness
        {
            Db = db,
            Repository = repository,
            FakeEmployee = employee,
            FakeWorkLocation = workLocation,
            OrganizationLookup = organizationLookup,
            CheckIn = new CheckInUseCase(repository, currentUser, employee, authentication),
            CheckOut = new CheckOutUseCase(repository, currentUser, employee, authentication),
            Scan = new ScanAttendanceUseCase(
                repository,
                currentUser,
                employee,
                authentication,
                Microsoft.Extensions.Options.Options.Create(new AriaHR.Modules.Attendance.Application.Options.AttendancePolicyOptions
                {
                    ShiftValidationEnabled = false
                }))
        };
    }

    private static CheckInRequest CheckInRequest(
        double distanceMeters = 3,
        double accuracyMeters = 4,
        string? qrCodeToken = null,
        string method = "GPS",
        bool includeGps = true)
        => new()
        {
            Method = method,
            QRCodeToken = qrCodeToken,
            Latitude = includeGps ? (double)LatitudeAt(distanceMeters) : null,
            Longitude = includeGps ? (double)WorkLocationLongitude : null,
            Accuracy = includeGps ? accuracyMeters : null
        };

    private static CheckOutRequest CheckOutRequest(
        double distanceMeters = 3,
        double? accuracyMeters = 4,
        string? qrCodeToken = null)
        => new()
        {
            QRCodeToken = qrCodeToken,
            Latitude = (double)LatitudeAt(distanceMeters),
            Longitude = (double)WorkLocationLongitude,
            Accuracy = accuracyMeters
        };

    [Fact]
    public async Task GpsOnlyCenter_CheckIn_SucceedsWithoutQrCode()
    {
        using var harness = CreateHarness(AttendanceMethod.GpsOnly);

        var result = await harness.CheckIn.ExecuteAsync(CheckInRequest());

        Assert.Equal("Present", result.Status);
        Assert.Equal("GPS", result.Method);
        Assert.Null(result.QRCodeId);
        Assert.Equal((double)LatitudeAt(3), result.CheckInLatitude!.Value, 6);
        Assert.NotNull(result.CheckInDistanceInMeters);
    }

    [Fact]
    public async Task GpsOnlyCenter_QrAuthentication_IsRejected()
    {
        using var harness = CreateHarness(AttendanceMethod.GpsOnly);

        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() =>
            harness.CheckIn.ExecuteAsync(CheckInRequest(qrCodeToken: "any-token", method: "QRCode")));

        Assert.Equal(AttendanceErrorCodes.QrCodeNotAllowed, ex.Code);
        Assert.Equal(400, ex.StatusCode);
        Assert.Empty(await harness.Db.AttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task GpsAndQrCenter_CheckInWithoutQrCode_IsRejected()
    {
        using var harness = CreateHarness(AttendanceMethod.GpsAndQr);

        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() => harness.CheckIn.ExecuteAsync(CheckInRequest()));

        Assert.Equal(AttendanceErrorCodes.QrCodeRequired, ex.Code);
        Assert.Empty(await harness.Db.AttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task GpsAndQrCenter_QrCodeWithoutGps_IsRejected()
    {
        using var harness = CreateHarness(AttendanceMethod.GpsAndQr);

        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() =>
            harness.CheckIn.ExecuteAsync(CheckInRequest(qrCodeToken: "token", method: "QRCode", includeGps: false)));

        Assert.Equal(AttendanceErrorCodes.GpsRequired, ex.Code);
        Assert.Empty(await harness.Db.AttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task GpsAndQrCenter_ValidQrAndGps_RegistersAttendance()
    {
        using var harness = CreateHarness(AttendanceMethod.GpsAndQr);

        var result = await harness.CheckIn.ExecuteAsync(CheckInRequest(qrCodeToken: "token", method: "QRCode"));

        Assert.Equal("Present", result.Status);
        Assert.Equal("QRCode", result.Method);
        Assert.NotNull(result.QRCodeId);
        Assert.True(result.IsWithinGeofence);

        var record = await harness.Db.AttendanceRecords.SingleAsync();
        Assert.Equal(harness.FakeWorkLocation.WorkLocationId, record.WorkLocationId);
        Assert.Equal(harness.FakeWorkLocation.QrCodeId, record.QRCodeId);
    }

    [Fact]
    public async Task GpsAndQrCenter_OutsideAllowedRadius_IsRejected()
    {
        using var harness = CreateHarness(AttendanceMethod.GpsAndQr);

        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() =>
            harness.CheckIn.ExecuteAsync(CheckInRequest(distanceMeters: 60, accuracyMeters: 2, qrCodeToken: "token", method: "QRCode")));

        Assert.Equal(AttendanceErrorCodes.OutsideAllowedRadius, ex.Code);
        Assert.Equal("Outside", ex.Data!.GeofenceOutcome);
        Assert.Empty(await harness.Db.AttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task GpsOnlyCenter_OutsideAllowedRadius_IsRejected()
    {
        using var harness = CreateHarness(AttendanceMethod.GpsOnly);

        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() =>
            harness.CheckIn.ExecuteAsync(CheckInRequest(distanceMeters: 60, accuracyMeters: 2)));

        Assert.Equal(AttendanceErrorCodes.OutsideAllowedRadius, ex.Code);
        Assert.Empty(await harness.Db.AttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task QrCodeOfAnotherCenter_IsRejected()
    {
        using var harness = CreateHarness(AttendanceMethod.GpsAndQr);
        harness.FakeWorkLocation.OrganizationId = Guid.NewGuid();

        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() =>
            harness.CheckIn.ExecuteAsync(CheckInRequest(qrCodeToken: "token-of-another-center", method: "QRCode")));

        Assert.Equal(AttendanceErrorCodes.EmployeeNotAuthorized, ex.Code);
        Assert.Equal(403, ex.StatusCode);
        Assert.Empty(await harness.Db.AttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task ExpiredQrCode_IsRejected()
    {
        using var harness = CreateHarness(AttendanceMethod.GpsAndQr);
        harness.FakeWorkLocation.QrErrorCode = AttendanceErrorCodes.QrCodeExpired;
        harness.FakeWorkLocation.QrErrorMessage = "کد کیوآر منقضی شده است.";

        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() =>
            harness.CheckIn.ExecuteAsync(CheckInRequest(qrCodeToken: "expired-token", method: "QRCode")));

        Assert.Equal(AttendanceErrorCodes.QrCodeExpired, ex.Code);
        Assert.Empty(await harness.Db.AttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task GpsAndQrCenter_CheckOutWithoutQrCode_IsRejectedAndKeepsRecordOpen()
    {
        using var harness = CreateHarness(AttendanceMethod.GpsAndQr);

        await harness.CheckIn.ExecuteAsync(CheckInRequest(qrCodeToken: "token", method: "QRCode"));

        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() => harness.CheckOut.ExecuteAsync(CheckOutRequest()));

        Assert.Equal(AttendanceErrorCodes.QrCodeRequired, ex.Code);

        var record = await harness.Db.AttendanceRecords.SingleAsync();
        Assert.Null(record.CheckOutTime);
        Assert.Equal("Present", record.Status);
    }

    [Fact]
    public async Task GpsAndQrCenter_CheckOutWithQrAndGps_CompletesRecord()
    {
        using var harness = CreateHarness(AttendanceMethod.GpsAndQr);

        await harness.CheckIn.ExecuteAsync(CheckInRequest(qrCodeToken: "token", method: "QRCode"));
        var result = await harness.CheckOut.ExecuteAsync(CheckOutRequest(qrCodeToken: "token"));

        Assert.Equal("Completed", result.Status);
        Assert.NotNull(result.CheckOutTime);
        Assert.NotNull(result.CheckOutDistanceInMeters);
        Assert.Null(await harness.Repository.GetActiveCheckInByEmployeeIdAsync(harness.FakeEmployee.EmployeeId));
    }

    [Fact]
    public async Task GpsOnlyCenter_ScanWithoutQrCode_RegistersGpsAttendance()
    {
        using var harness = CreateHarness(AttendanceMethod.GpsOnly);

        var response = await harness.Scan.ExecuteAsync(new ScanAttendanceRequest
        {
            Latitude = LatitudeAt(3),
            Longitude = WorkLocationLongitude,
            GpsAccuracyInMeters = 4,
            LocationTimestampUtc = DateTime.UtcNow
        });

        Assert.True(response.Success);

        var record = await harness.Db.AttendanceRecords.SingleAsync();
        Assert.Equal("GPS", record.Method);
        Assert.Null(record.QRCodeId);
        Assert.Equal(harness.FakeWorkLocation.WorkLocationId, record.WorkLocationId);
    }

    [Fact]
    public async Task GpsOnlyCenter_CheckOut_DoesNotRequireQrCode()
    {
        using var harness = CreateHarness(AttendanceMethod.GpsOnly);

        await harness.CheckIn.ExecuteAsync(CheckInRequest());
        var result = await harness.CheckOut.ExecuteAsync(CheckOutRequest());

        Assert.Equal("Completed", result.Status);
        Assert.NotNull(result.CheckOutTime);
    }

    [Fact]
    public async Task CheckOut_WithoutGps_IsRejectedWithGpsRequired()
    {
        using var harness = CreateHarness(AttendanceMethod.GpsOnly);

        await harness.CheckIn.ExecuteAsync(CheckInRequest());

        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() =>
            harness.CheckOut.ExecuteAsync(new CheckOutRequest()));

        Assert.Equal(AttendanceErrorCodes.GpsRequired, ex.Code);

        var record = await harness.Db.AttendanceRecords.SingleAsync();
        Assert.Null(record.CheckOutTime);
    }

    [Fact]
    public async Task CheckOut_WithoutAccuracy_IsRejectedWithGpsRequired()
    {
        using var harness = CreateHarness(AttendanceMethod.GpsOnly);

        await harness.CheckIn.ExecuteAsync(CheckInRequest());

        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() =>
            harness.CheckOut.ExecuteAsync(CheckOutRequest(accuracyMeters: null)));

        Assert.Equal(AttendanceErrorCodes.GpsRequired, ex.Code);
    }

    [Fact]
    public async Task GpsOnlyCenter_CheckOutOutsideRadius_IsRejected()
    {
        using var harness = CreateHarness(AttendanceMethod.GpsOnly);

        await harness.CheckIn.ExecuteAsync(CheckInRequest());

        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() =>
            harness.CheckOut.ExecuteAsync(CheckOutRequest(distanceMeters: 60, accuracyMeters: 2)));

        Assert.Equal(AttendanceErrorCodes.OutsideAllowedRadius, ex.Code);

        var record = await harness.Db.AttendanceRecords.SingleAsync();
        Assert.Null(record.CheckOutTime);
    }

    [Fact]
    public async Task ScanEndpoint_RejectsQrAuthenticationInGpsOnlyCenter()
    {
        using var harness = CreateHarness(AttendanceMethod.GpsOnly);

        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() =>
            harness.Scan.ExecuteAsync(new ScanAttendanceRequest
            {
                QRCodeToken = "token",
                Latitude = LatitudeAt(3),
                Longitude = WorkLocationLongitude,
                GpsAccuracyInMeters = 4,
                LocationTimestampUtc = DateTime.UtcNow
            }));

        Assert.Equal(AttendanceErrorCodes.QrCodeNotAllowed, ex.Code);
        Assert.Empty(await harness.Db.AttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task CenterWithUnresolvableConfiguration_FailsClosedToGpsAndQr()
    {
        var knownOrganization = Guid.NewGuid();
        using var harness = CreateHarness(AttendanceMethod.GpsOnly, knownOrganizationId: knownOrganization);

        // The employee belongs to a different center than the one the lookup can resolve.
        harness.FakeEmployee.OrganizationId = Guid.NewGuid();

        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() => harness.CheckIn.ExecuteAsync(CheckInRequest()));

        Assert.Equal(AttendanceErrorCodes.QrCodeRequired, ex.Code);
        Assert.Empty(await harness.Db.AttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task ClientCannotDowngradeGpsAndQrCenterByClaimingGpsMethod()
    {
        using var harness = CreateHarness(AttendanceMethod.GpsAndQr);

        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() =>
            harness.CheckIn.ExecuteAsync(CheckInRequest(method: "GPS")));

        Assert.Equal(AttendanceErrorCodes.QrCodeRequired, ex.Code);
        Assert.Empty(await harness.Db.AttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task ClientCannotUpgradeGpsOnlyCenterByClaimingQrMethod()
    {
        using var harness = CreateHarness(AttendanceMethod.GpsOnly);

        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() =>
            harness.CheckIn.ExecuteAsync(CheckInRequest(method: "QRCode", qrCodeToken: "token")));

        Assert.Equal(AttendanceErrorCodes.QrCodeNotAllowed, ex.Code);
    }

    [Fact]
    public async Task DuplicateCheckIn_IsRejectedForGpsOnlyCenter()
    {
        using var harness = CreateHarness(AttendanceMethod.GpsOnly);

        await harness.CheckIn.ExecuteAsync(CheckInRequest());

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => harness.CheckIn.ExecuteAsync(CheckInRequest()));
        Assert.Contains("ورود فعال", ex.Message);
        Assert.Single(await harness.Db.AttendanceRecords.ToListAsync());
    }

    private sealed class FakeCurrentUser : ICurrentUserService
    {
        public Guid UserId { get; set; } = Guid.NewGuid();
        public Guid? OrganizationId { get; set; } = Guid.NewGuid();
        public IReadOnlyList<string> Roles { get; set; } = new List<string> { "Employee" };
        public bool IsInRole(string role) => Roles.Contains(role);
        public Guid ResolveOrganizationId(Guid? requestOrgId) => OrganizationId ?? Guid.Empty;
    }

    private sealed class FakeEmployee : IEmployeeLookupService
    {
        public Guid EmployeeId { get; set; } = Guid.NewGuid();
        public Guid OrganizationId { get; set; } = Guid.NewGuid();

        public Task<(Guid EmployeeId, Guid OrganizationId)?> GetEmployeeDetailsByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
            => Task.FromResult<(Guid EmployeeId, Guid OrganizationId)?>((EmployeeId, OrganizationId));

        public Task<IReadOnlyDictionary<Guid, (string FirstName, string LastName, string FullName)>> GetEmployeeNamesByIdsAsync(IEnumerable<Guid> employeeIds, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyDictionary<Guid, (string FirstName, string LastName, string FullName)>>(
                employeeIds.ToDictionary(id => id, id => ("Test", "Employee", "Test Employee")));
    }

    private sealed class FakeWorkLocation : IWorkLocationLookupService
    {
        public Guid OrganizationId { get; set; } = Guid.NewGuid();
        public Guid WorkLocationId { get; } = Guid.NewGuid();
        public Guid? QrCodeId { get; } = Guid.NewGuid();
        public string? QrErrorCode { get; set; }
        public string? QrErrorMessage { get; set; }

        public Task<WorkLocationDetailsDto?> GetWorkLocationByIdAsync(Guid workLocationId, CancellationToken cancellationToken = default)
            => Task.FromResult<WorkLocationDetailsDto?>(Build());

        public Task<WorkLocationDetailsDto?> GetWorkLocationForOrganizationAsync(Guid organizationId, CancellationToken cancellationToken = default)
        {
            OrganizationId = organizationId;
            return Task.FromResult<WorkLocationDetailsDto?>(Build());
        }

        public Task<QrCodeValidationResultDto> ValidateQrCodeAsync(string qrCodeToken, Guid? expectedOrganizationId = null, DateTime? nowUtc = null, CancellationToken cancellationToken = default)
        {
            if (!string.IsNullOrWhiteSpace(QrErrorCode))
            {
                return Task.FromResult(new QrCodeValidationResultDto(
                    false,
                    QrErrorCode,
                    null,
                    WorkLocationId,
                    OrganizationId,
                    "Dynamic",
                    QrErrorMessage ?? "کد کیوآر معتبر نمی‌باشد."));
            }

            return Task.FromResult(new QrCodeValidationResultDto(
                true,
                null,
                QrCodeId,
                WorkLocationId,
                OrganizationId,
                "Dynamic",
                null));
        }

        private WorkLocationDetailsDto Build() => new(
            WorkLocationId,
            OrganizationId,
            "Main Site",
            WorkLocationLatitude,
            WorkLocationLongitude,
            AllowedRadiusMeters,
            IsActive: true,
            QrCodeEnabled: true,
            QrRotationIntervalMinutes: 5);
    }
}
