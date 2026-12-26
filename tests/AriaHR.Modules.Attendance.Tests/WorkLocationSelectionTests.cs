using AriaHR.Modules.Attendance.API.Controllers;
using AriaHR.Modules.Attendance.Application;
using AriaHR.Modules.Attendance.Application.Authentication;
using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.Exceptions;
using AriaHR.Modules.Attendance.Application.Options;
using AriaHR.Modules.Attendance.Application.UseCases;
using AriaHR.Modules.Attendance.Infrastructure.Persistence;
using AriaHR.Modules.Attendance.Infrastructure.Repositories;
using AriaHR.Shared.Enums;
using AriaHR.Shared.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace AriaHR.Modules.Attendance.Tests;

/// <summary>
/// Work-location-based attendance verification: explicit selection, authorization of the selected location,
/// GPS_ONLY and QR_CODE_AND_GPS behaviour, check-in/check-out rules and regression guards against any
/// center-level attendance method fallback or automatic nearest-location selection.
/// </summary>
public class WorkLocationSelectionTests
{
    private const decimal SiteLatitude = 35.689200m;
    private const decimal SiteLongitude = 51.389000m;
    private const double MaxGpsAccuracy = 50;

    private static readonly Guid PrimaryLocationId = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");
    private static readonly Guid QrLocationId = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000002");
    private static readonly Guid ForeignLocationId = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000003");
    private static readonly Guid FarLocationId = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000004");

    private sealed class FakeCurrentUserService : ICurrentUserService
    {
        public Guid UserId { get; set; } = Guid.NewGuid();
        public Guid? OrganizationId { get; set; } = Guid.NewGuid();
        public IReadOnlyList<string> Roles { get; set; } = new List<string> { "Employee" };
        public bool IsInRole(string role) => Roles.Contains(role);
        public Guid ResolveOrganizationId(Guid? requestOrgId) => OrganizationId ?? Guid.Empty;
    }

    private sealed class FakeEmployeeLookupService : IEmployeeLookupService
    {
        public Guid EmployeeId { get; set; } = Guid.NewGuid();
        public Guid OrganizationId { get; set; } = Guid.NewGuid();
        public bool HasEmployee { get; set; } = true;

        public Task<(Guid EmployeeId, Guid OrganizationId)?> GetEmployeeDetailsByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            if (!HasEmployee)
            {
                return Task.FromResult<(Guid EmployeeId, Guid OrganizationId)?>(null);
            }

            return Task.FromResult<(Guid EmployeeId, Guid OrganizationId)?>((EmployeeId, OrganizationId));
        }

        public Task<IReadOnlyDictionary<Guid, (string FirstName, string LastName, string FullName)>> GetEmployeeNamesByIdsAsync(IEnumerable<Guid> employeeIds, CancellationToken cancellationToken = default)
        {
            var dictionary = employeeIds.ToDictionary(id => id, id => ("Test", "Employee", "Test Employee"));
            return Task.FromResult<IReadOnlyDictionary<Guid, (string FirstName, string LastName, string FullName)>>(dictionary);
        }
    }

    private sealed class FakeWorkLocationLookupService : IWorkLocationLookupService
    {
        public List<WorkLocationDetailsDto> Locations { get; } = new();

        /// <summary>Valid QR tokens belong to this location. Set to a different id to simulate a mismatched token.</summary>
        public Guid? QrOwnerWorkLocationId { get; set; }

        public string? QrErrorCode { get; set; }
        public string? QrErrorMessage { get; set; }

        public Task<WorkLocationDetailsDto?> GetWorkLocationByIdAsync(Guid workLocationId, CancellationToken cancellationToken = default)
            => Task.FromResult(Locations.FirstOrDefault(location => location.Id == workLocationId));

        public Task<IReadOnlyList<WorkLocationDetailsDto>> GetActiveWorkLocationsForOrganizationAsync(Guid organizationId, CancellationToken cancellationToken = default)
        {
            IReadOnlyList<WorkLocationDetailsDto> active = Locations
                .Where(location => location.OrganizationId == organizationId && location.IsActive)
                .ToList();

            return Task.FromResult(active);
        }

        public Task<QrCodeValidationResultDto> ValidateQrCodeAsync(string qrCodeToken, Guid? expectedOrganizationId = null, DateTime? nowUtc = null, CancellationToken cancellationToken = default)
        {
            if (!string.IsNullOrWhiteSpace(QrErrorCode))
            {
                return Task.FromResult(new QrCodeValidationResultDto(
                    false,
                    QrErrorCode,
                    null,
                    null,
                    null,
                    "Dynamic",
                    QrErrorMessage ?? "کد کیوآر معتبر نمی‌باشد."));
            }

            return Task.FromResult(new QrCodeValidationResultDto(
                true,
                null,
                Guid.NewGuid(),
                QrOwnerWorkLocationId ?? PrimaryLocationId,
                expectedOrganizationId,
                "Dynamic",
                null));
        }
    }

    private sealed class Harness : IDisposable
    {
        public required AttendanceDbContext Db { get; init; }
        public required AttendanceRecordRepository Repository { get; init; }
        public required FakeCurrentUserService CurrentUser { get; init; }
        public required FakeEmployeeLookupService EmployeeLookup { get; init; }
        public required FakeWorkLocationLookupService LocationLookup { get; init; }
        public required AttendanceAuthenticationService Authentication { get; init; }
        public required ScanAttendanceUseCase Scan { get; init; }
        public required CheckInUseCase CheckIn { get; init; }
        public required CheckOutUseCase CheckOut { get; init; }

        public void Dispose() => Db.Dispose();
    }

    private static Harness CreateHarness()
    {
        var db = new AttendanceDbContext(
            new DbContextOptionsBuilder<AttendanceDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options);

        var repository = new AttendanceRecordRepository(db);
        var currentUser = new FakeCurrentUserService();
        var employeeLookup = new FakeEmployeeLookupService { OrganizationId = currentUser.OrganizationId!.Value };
        var locationLookup = new FakeWorkLocationLookupService();

        // A GPS_ONLY site and a QR_CODE_AND_GPS site of the employee's own center.
        AddLocation(locationLookup, PrimaryLocationId, employeeLookup.OrganizationId, AttendanceMethod.GpsOnly);
        AddLocation(locationLookup, QrLocationId, employeeLookup.OrganizationId, AttendanceMethod.GpsAndQr);

        var gpsOptions = Options.Create(new GpsValidationOptions
        {
            MaxGpsAccuracyInMeters = MaxGpsAccuracy,
            MaxLocationAgeSeconds = 120,
            MaxFutureSkewSeconds = 30
        });

        var authentication = new AttendanceAuthenticationService(locationLookup, gpsOptions);

        return new Harness
        {
            Db = db,
            Repository = repository,
            CurrentUser = currentUser,
            EmployeeLookup = employeeLookup,
            LocationLookup = locationLookup,
            Authentication = authentication,
            Scan = new ScanAttendanceUseCase(
                repository,
                currentUser,
                employeeLookup,
                locationLookup,
                authentication,
                Options.Create(new AttendancePolicyOptions())),
            CheckIn = new CheckInUseCase(repository, currentUser, employeeLookup, authentication),
            CheckOut = new CheckOutUseCase(repository, currentUser, employeeLookup, authentication)
        };
    }

    private static WorkLocationDetailsDto AddLocation(
        FakeWorkLocationLookupService lookup,
        Guid id,
        Guid organizationId,
        AttendanceMethod mode,
        bool isActive = true,
        double distanceOffsetMeters = 0,
        decimal radiusMeters = 5m)
    {
        var location = new WorkLocationDetailsDto(
            id,
            organizationId,
            $"Site {id.ToString()[^1]}",
            SiteLatitude + LatitudeOffsetFor(distanceOffsetMeters),
            SiteLongitude,
            radiusMeters,
            isActive,
            mode == AttendanceMethod.GpsAndQr,
            5,
            mode);

        lookup.Locations.Add(location);
        return location;
    }

    private static decimal LatitudeOffsetFor(double distanceMeters)
    {
        const double metersPerDegreeLatitude = 6_371_000d * Math.PI / 180d;
        return (decimal)(distanceMeters / metersPerDegreeLatitude);
    }

    private static ScanAttendanceRequest ScanRequest(
        Guid? workLocationId,
        double distanceMeters = 2,
        double accuracyMeters = 2,
        string? qrToken = "signed-token",
        string? action = null,
        string? idempotencyKey = null,
        DateTime? timestamp = null)
    {
        return new ScanAttendanceRequest
        {
            WorkLocationId = workLocationId,
            QRCodeToken = qrToken,
            Latitude = SiteLatitude + LatitudeOffsetFor(distanceMeters),
            Longitude = SiteLongitude,
            GpsAccuracyInMeters = accuracyMeters,
            LocationTimestampUtc = timestamp ?? DateTime.UtcNow,
            AttendanceAction = action,
            IdempotencyKey = idempotencyKey
        };
    }

    private static CheckInRequest CheckInRequestFor(Guid? workLocationId, double distanceMeters = 2, string? qrToken = null)
    {
        return new CheckInRequest
        {
            WorkLocationId = workLocationId,
            Latitude = (double)(SiteLatitude + LatitudeOffsetFor(distanceMeters)),
            Longitude = (double)SiteLongitude,
            Accuracy = 2,
            QRCodeToken = qrToken
        };
    }

    private static async Task<AttendanceScanException> ExpectScanFailureAsync(
        ScanAttendanceUseCase useCase,
        ScanAttendanceRequest request)
    {
        return await Assert.ThrowsAsync<AttendanceScanException>(() => useCase.ExecuteAsync(request));
    }

    // ---------------------------------------------------------------------------------------------
    // Work location authorization
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public async Task AuthorizedWorkLocation_RegistersAttendance()
    {
        using var harness = CreateHarness();

        var response = await harness.Scan.ExecuteAsync(ScanRequest(PrimaryLocationId, qrToken: null));

        Assert.True(response.Success);
        Assert.Equal(PrimaryLocationId, response.Data!.WorkLocationId);

        var record = await harness.Db.AttendanceRecords.SingleAsync();
        Assert.Equal(PrimaryLocationId, record.WorkLocationId);
        Assert.Equal(harness.EmployeeLookup.OrganizationId, record.OrganizationId);
        Assert.Equal(harness.EmployeeLookup.EmployeeId, record.EmployeeId);
    }

    [Fact]
    public async Task WorkLocationOfAnotherCenter_IsRejected()
    {
        using var harness = CreateHarness();
        AddLocation(harness.LocationLookup, ForeignLocationId, Guid.NewGuid(), AttendanceMethod.GpsOnly);

        var ex = await ExpectScanFailureAsync(harness.Scan, ScanRequest(ForeignLocationId, qrToken: null));

        Assert.Equal(AttendanceErrorCodes.WorkLocationAccessDenied, ex.Code);
        Assert.Equal(403, ex.StatusCode);
        Assert.Empty(await harness.Db.AttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task AnotherCenterWorkLocation_CannotBeUsedThroughTheCheckInEndpoint()
    {
        using var harness = CreateHarness();
        AddLocation(harness.LocationLookup, ForeignLocationId, Guid.NewGuid(), AttendanceMethod.GpsOnly);

        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() =>
            harness.CheckIn.ExecuteAsync(CheckInRequestFor(ForeignLocationId)));

        Assert.Equal(AttendanceErrorCodes.WorkLocationAccessDenied, ex.Code);
        Assert.Empty(await harness.Db.AttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task QRCodeOfAnotherCenter_IsRejected()
    {
        using var harness = CreateHarness();
        harness.LocationLookup.QrErrorCode = AttendanceErrorCodes.EmployeeNotAuthorized;

        var ex = await ExpectScanFailureAsync(harness.Scan, ScanRequest(QrLocationId));

        Assert.Equal(AttendanceErrorCodes.EmployeeNotAuthorized, ex.Code);
        Assert.Equal(403, ex.StatusCode);
        Assert.Empty(await harness.Db.AttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task InactiveWorkLocation_IsRejected()
    {
        using var harness = CreateHarness();
        AddLocation(harness.LocationLookup, FarLocationId, harness.EmployeeLookup.OrganizationId, AttendanceMethod.GpsOnly, isActive: false);

        var ex = await ExpectScanFailureAsync(harness.Scan, ScanRequest(FarLocationId, qrToken: null));

        Assert.Equal(AttendanceErrorCodes.WorkLocationInactive, ex.Code);
        Assert.Empty(await harness.Db.AttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task NonexistentWorkLocation_IsRejected()
    {
        using var harness = CreateHarness();

        var ex = await ExpectScanFailureAsync(harness.Scan, ScanRequest(Guid.NewGuid(), qrToken: null));

        Assert.Equal(AttendanceErrorCodes.WorkLocationNotFound, ex.Code);
        Assert.Equal(404, ex.StatusCode);
        Assert.Empty(await harness.Db.AttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task MissingWorkLocation_IsRejected()
    {
        using var harness = CreateHarness();

        var ex = await ExpectScanFailureAsync(harness.Scan, ScanRequest(null, qrToken: null));

        Assert.Equal(AttendanceErrorCodes.WorkLocationRequired, ex.Code);
        Assert.Empty(await harness.Db.AttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task WorkLocationWithInvalidVerificationMode_IsRejected()
    {
        using var harness = CreateHarness();
        AddLocation(harness.LocationLookup, FarLocationId, harness.EmployeeLookup.OrganizationId, (AttendanceMethod)99);

        var ex = await ExpectScanFailureAsync(harness.Scan, ScanRequest(FarLocationId, qrToken: null));

        Assert.Equal(AttendanceErrorCodes.AttendanceMethodInvalid, ex.Code);
        Assert.Empty(await harness.Db.AttendanceRecords.ToListAsync());
    }

    // ---------------------------------------------------------------------------------------------
    // GPS_ONLY
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public async Task GpsOnly_ValidGpsInsideRadius_IsAccepted()
    {
        using var harness = CreateHarness();

        var response = await harness.Scan.ExecuteAsync(ScanRequest(PrimaryLocationId, distanceMeters: 3, accuracyMeters: 1, qrToken: null));

        Assert.True(response.Success);
        Assert.Equal("GpsOnly", response.Data!.AttendanceMethod);
        Assert.False(response.Data.QrCodeVerified);
        Assert.Equal("GPS", (await harness.Db.AttendanceRecords.SingleAsync()).Method);
    }

    [Fact]
    public async Task GpsOnly_OutsideRadius_IsRejected()
    {
        using var harness = CreateHarness();

        var ex = await ExpectScanFailureAsync(harness.Scan, ScanRequest(PrimaryLocationId, distanceMeters: 40, qrToken: null));

        Assert.Equal(AttendanceErrorCodes.OutsideAllowedRadius, ex.Code);
        Assert.Empty(await harness.Db.AttendanceRecords.ToListAsync());
    }

    [Theory]
    [InlineData(91, 51.389)]
    [InlineData(35.6892, 200)]
    public async Task GpsOnly_InvalidCoordinates_AreRejected(double latitude, double longitude)
    {
        using var harness = CreateHarness();
        var request = ScanRequest(PrimaryLocationId, qrToken: null);
        request.Latitude = (decimal)latitude;
        request.Longitude = (decimal)longitude;

        var ex = await ExpectScanFailureAsync(harness.Scan, request);

        Assert.Equal(AttendanceErrorCodes.LocationCoordinatesInvalid, ex.Code);
    }

    [Fact]
    public async Task GpsOnly_AccuracyAboveThreshold_IsRejected()
    {
        using var harness = CreateHarness();

        var ex = await ExpectScanFailureAsync(harness.Scan, ScanRequest(PrimaryLocationId, accuracyMeters: MaxGpsAccuracy + 10, qrToken: null));

        Assert.Equal(AttendanceErrorCodes.LocationAccuracyInsufficient, ex.Code);
    }

    [Fact]
    public async Task GpsOnly_QrCodeIsNotRequiredAndIsNotAFallbackRequirement()
    {
        using var harness = CreateHarness();

        // No QR token at all: the QR-required location of the same center must not change the rule.
        var response = await harness.Scan.ExecuteAsync(ScanRequest(PrimaryLocationId, distanceMeters: 1, qrToken: null));

        Assert.True(response.Success);
        Assert.False(response.Data!.QrCodeVerified);

        var record = await harness.Db.AttendanceRecords.SingleAsync();
        Assert.Null(record.QRCodeId);
        Assert.Equal("GPS", record.Method);
    }

    [Fact]
    public async Task GpsOnly_SuppliedQrCode_IsRejectedInsteadOfSilentlyIgnored()
    {
        using var harness = CreateHarness();

        var ex = await ExpectScanFailureAsync(harness.Scan, ScanRequest(PrimaryLocationId, qrToken: "signed-token"));

        Assert.Equal(AttendanceErrorCodes.QrCodeNotAllowed, ex.Code);
        Assert.Empty(await harness.Db.AttendanceRecords.ToListAsync());
    }

    // ---------------------------------------------------------------------------------------------
    // QR_CODE_AND_GPS
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public async Task QrCodeAndGps_ValidGpsAndQr_AreAccepted()
    {
        using var harness = CreateHarness();
        harness.LocationLookup.QrOwnerWorkLocationId = QrLocationId;

        var response = await harness.Scan.ExecuteAsync(ScanRequest(QrLocationId, qrToken: "signed-token"));

        Assert.True(response.Success);
        Assert.Equal("GpsAndQr", response.Data!.AttendanceMethod);
        Assert.True(response.Data.QrCodeVerified);

        var record = await harness.Db.AttendanceRecords.SingleAsync();
        Assert.Equal("QRCode", record.Method);
        Assert.Equal(QrLocationId, record.WorkLocationId);
        Assert.NotNull(record.QRCodeId);
    }

    [Fact]
    public async Task QrCodeAndGps_MissingQr_IsRejected()
    {
        using var harness = CreateHarness();

        var ex = await ExpectScanFailureAsync(harness.Scan, ScanRequest(QrLocationId, qrToken: null));

        Assert.Equal(AttendanceErrorCodes.QrCodeRequired, ex.Code);
        Assert.Equal(QrLocationId, ex.Data!.WorkLocationId);
        Assert.Empty(await harness.Db.AttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task QrCodeAndGps_InvalidQr_IsRejected()
    {
        using var harness = CreateHarness();
        harness.LocationLookup.QrErrorCode = AttendanceErrorCodes.QrCodeInvalid;

        var ex = await ExpectScanFailureAsync(harness.Scan, ScanRequest(QrLocationId));

        Assert.Equal(AttendanceErrorCodes.QrCodeInvalid, ex.Code);
        Assert.Empty(await harness.Db.AttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task QrCodeAndGps_ExpiredQr_IsRejected()
    {
        using var harness = CreateHarness();
        harness.LocationLookup.QrErrorCode = AttendanceErrorCodes.QrCodeExpired;

        var ex = await ExpectScanFailureAsync(harness.Scan, ScanRequest(QrLocationId));

        Assert.Equal(AttendanceErrorCodes.QrCodeExpired, ex.Code);
        Assert.Empty(await harness.Db.AttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task QrCodeAndGps_QrOfAnotherWorkLocation_IsRejected()
    {
        using var harness = CreateHarness();
        harness.LocationLookup.QrOwnerWorkLocationId = PrimaryLocationId;

        var ex = await ExpectScanFailureAsync(harness.Scan, ScanRequest(QrLocationId));

        Assert.Equal(AttendanceErrorCodes.QrCodeLocationMismatch, ex.Code);
        Assert.Equal(QrLocationId, ex.Data!.WorkLocationId);
        Assert.Empty(await harness.Db.AttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task QrCodeAndGps_QrOfAnInactiveWorkLocation_IsRejected()
    {
        using var harness = CreateHarness();
        harness.LocationLookup.QrErrorCode = AttendanceErrorCodes.WorkLocationInactive;

        var ex = await ExpectScanFailureAsync(harness.Scan, ScanRequest(QrLocationId));

        Assert.Equal(AttendanceErrorCodes.WorkLocationInactive, ex.Code);
        Assert.Empty(await harness.Db.AttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task QrCodeAndGps_GpsOutsideSelectedRadius_IsRejectedEvenWithValidQr()
    {
        using var harness = CreateHarness();
        harness.LocationLookup.QrOwnerWorkLocationId = QrLocationId;

        var ex = await ExpectScanFailureAsync(harness.Scan, ScanRequest(QrLocationId, distanceMeters: 45));

        Assert.Equal(AttendanceErrorCodes.OutsideAllowedRadius, ex.Code);
        Assert.Empty(await harness.Db.AttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task QrCodeAndGps_GpsInsideAnotherLocationDoesNotAuthorizeTheSelectedOne()
    {
        using var harness = CreateHarness();

        // The reading is exactly on the GPS_ONLY site, but the QR-required site is 300 m away.
        var qrSite = harness.LocationLookup.Locations.Single(location => location.Id == QrLocationId);
        harness.LocationLookup.Locations.Remove(qrSite);
        AddLocation(harness.LocationLookup, QrLocationId, harness.EmployeeLookup.OrganizationId, AttendanceMethod.GpsAndQr, distanceOffsetMeters: 300);
        harness.LocationLookup.QrOwnerWorkLocationId = QrLocationId;

        var ex = await ExpectScanFailureAsync(harness.Scan, ScanRequest(QrLocationId, distanceMeters: 0));

        Assert.Equal(AttendanceErrorCodes.OutsideAllowedRadius, ex.Code);
        Assert.Empty(await harness.Db.AttendanceRecords.ToListAsync());
    }

    // ---------------------------------------------------------------------------------------------
    // Check-in / Check-out
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public async Task CheckIn_WithSelectedWorkLocation_IsPersisted()
    {
        using var harness = CreateHarness();

        var result = await harness.CheckIn.ExecuteAsync(CheckInRequestFor(PrimaryLocationId));

        Assert.Equal(PrimaryLocationId, result.WorkLocationId);
        Assert.Equal("Present", result.Status);
        Assert.True(result.IsWithinGeofence);
    }

    [Fact]
    public async Task CheckIn_WithoutWorkLocation_IsRejected()
    {
        using var harness = CreateHarness();

        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() =>
            harness.CheckIn.ExecuteAsync(CheckInRequestFor(null)));

        Assert.Equal(AttendanceErrorCodes.WorkLocationRequired, ex.Code);
        Assert.Empty(await harness.Db.AttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task CheckIn_Duplicate_IsRejected()
    {
        using var harness = CreateHarness();

        await harness.CheckIn.ExecuteAsync(CheckInRequestFor(PrimaryLocationId));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            harness.CheckIn.ExecuteAsync(CheckInRequestFor(PrimaryLocationId)));

        Assert.Single(await harness.Db.AttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task CheckOut_IsVerifiedAgainstTheCheckInWorkLocation()
    {
        using var harness = CreateHarness();

        await harness.CheckIn.ExecuteAsync(CheckInRequestFor(PrimaryLocationId));

        var result = await harness.CheckOut.ExecuteAsync(new CheckOutRequest
        {
            Latitude = (double)SiteLatitude,
            Longitude = (double)SiteLongitude,
            Accuracy = 3
        });

        Assert.NotNull(result.CheckOutTime);
        Assert.Equal("Completed", result.Status);
        Assert.Equal(PrimaryLocationId, result.WorkLocationId);
    }

    [Fact]
    public async Task CheckOut_WithAnotherWorkLocationThanTheOpenRecord_IsRejected()
    {
        using var harness = CreateHarness();

        await harness.CheckIn.ExecuteAsync(CheckInRequestFor(PrimaryLocationId));

        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() => harness.CheckOut.ExecuteAsync(new CheckOutRequest
        {
            WorkLocationId = QrLocationId,
            Latitude = (double)SiteLatitude,
            Longitude = (double)SiteLongitude,
            Accuracy = 3
        }));

        Assert.Equal(AttendanceErrorCodes.WorkLocationMismatch, ex.Code);

        var active = await harness.Repository.GetActiveCheckInByEmployeeIdAsync(harness.EmployeeLookup.EmployeeId);
        Assert.NotNull(active);
    }

    [Fact]
    public async Task CheckOut_KeepsTheQrRequirementOfTheCheckInLocation()
    {
        using var harness = CreateHarness();
        harness.LocationLookup.QrOwnerWorkLocationId = QrLocationId;

        await harness.Scan.ExecuteAsync(ScanRequest(QrLocationId, action: "CheckIn"));

        // Check-out without a QR code must fail: the open record belongs to the QR-required location.
        var ex = await ExpectScanFailureAsync(harness.Scan, ScanRequest(null, action: "CheckOut", qrToken: null));

        Assert.Equal(AttendanceErrorCodes.QrCodeRequired, ex.Code);

        var active = await harness.Repository.GetActiveCheckInByEmployeeIdAsync(harness.EmployeeLookup.EmployeeId);
        Assert.NotNull(active);
    }

    [Fact]
    public async Task CheckOut_WithoutActiveCheckIn_IsRejected()
    {
        using var harness = CreateHarness();

        var ex = await ExpectScanFailureAsync(harness.Scan, ScanRequest(PrimaryLocationId, action: "CheckOut", qrToken: null));

        Assert.Equal(AttendanceErrorCodes.InvalidAttendanceAction, ex.Code);
        Assert.Empty(await harness.Db.AttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task Scan_RepeatedIdempotencyKey_DoesNotCreateASecondRecord()
    {
        using var harness = CreateHarness();

        var first = await harness.Scan.ExecuteAsync(ScanRequest(PrimaryLocationId, qrToken: null, idempotencyKey: "key-1", action: "CheckIn"));
        var replay = await harness.Scan.ExecuteAsync(ScanRequest(PrimaryLocationId, qrToken: null, idempotencyKey: "key-1", action: "CheckIn"));

        Assert.True(replay.Data!.IsReplay);
        Assert.Equal(first.Data!.AttendanceId, replay.Data.AttendanceId);
        Assert.Single(await harness.Db.AttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task Scan_DifferentKeysForAnOpenRecord_AreRejectedAsDuplicate()
    {
        using var harness = CreateHarness();

        await harness.Scan.ExecuteAsync(ScanRequest(PrimaryLocationId, qrToken: null, idempotencyKey: "key-a", action: "CheckIn"));

        var ex = await ExpectScanFailureAsync(
            harness.Scan,
            ScanRequest(PrimaryLocationId, qrToken: null, idempotencyKey: "key-b", action: "CheckIn"));

        Assert.Equal(AttendanceErrorCodes.DuplicateAttendance, ex.Code);
        Assert.Single(await harness.Db.AttendanceRecords.ToListAsync());
    }

    // ---------------------------------------------------------------------------------------------
    // Work location list for selection
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public async Task GetMyWorkLocations_ReturnsOnlyAuthorizedActiveLocations()
    {
        using var harness = CreateHarness();
        AddLocation(harness.LocationLookup, ForeignLocationId, Guid.NewGuid(), AttendanceMethod.GpsOnly);
        var inactive = AddLocation(harness.LocationLookup, FarLocationId, harness.EmployeeLookup.OrganizationId, AttendanceMethod.GpsOnly, isActive: false);

        var useCase = new GetMyWorkLocationsUseCase(
            harness.CurrentUser,
            harness.EmployeeLookup,
            harness.LocationLookup,
            Options.Create(new GpsValidationOptions { MaxGpsAccuracyInMeters = MaxGpsAccuracy }));

        var locations = await useCase.ExecuteAsync();

        Assert.Equal(2, locations.Count);
        Assert.DoesNotContain(locations, location => location.WorkLocationId == ForeignLocationId);
        Assert.DoesNotContain(locations, location => location.WorkLocationId == inactive.Id);

        var gpsOnly = locations.Single(location => location.WorkLocationId == PrimaryLocationId);
        Assert.Equal("GPS_ONLY", gpsOnly.AttendanceVerificationMode);
        Assert.True(gpsOnly.GpsRequired);
        Assert.False(gpsOnly.QrCodeRequired);

        var qrSite = locations.Single(location => location.WorkLocationId == QrLocationId);
        Assert.Equal("QR_CODE_AND_GPS", qrSite.AttendanceVerificationMode);
        Assert.True(qrSite.QrCodeRequired);
        Assert.True(qrSite.QrCodeEnabled);
        Assert.Equal(5m, qrSite.AllowedRadiusInMeters);
        Assert.Equal(MaxGpsAccuracy, gpsOnly.MaxGpsAccuracyInMeters);
    }

    [Fact]
    public async Task GetMyWorkLocations_Controller_ReturnsOk()
    {
        using var harness = CreateHarness();
        var workLocationsUseCase = new GetMyWorkLocationsUseCase(harness.CurrentUser, harness.EmployeeLookup, harness.LocationLookup);

        var controller = new AttendanceController(
            harness.CheckIn,
            harness.CheckOut,
            new GetMyAttendanceStatusUseCase(harness.Repository, harness.CurrentUser, harness.EmployeeLookup),
            new GetMyAttendanceHistoryUseCase(harness.Repository, harness.CurrentUser, harness.EmployeeLookup),
            new GetOrganizationAttendanceUseCase(harness.Repository, harness.CurrentUser, harness.EmployeeLookup),
            new UpdateAttendanceStatusUseCase(harness.Repository, harness.CurrentUser, harness.EmployeeLookup),
            harness.Scan,
            getMyAttendanceAuthenticationConfigUseCase: null,
            getMyWorkLocationsUseCase: workLocationsUseCase);

        var result = await controller.GetMyWorkLocations(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var payload = Assert.IsAssignableFrom<IReadOnlyList<AvailableWorkLocationDto>>(ok.Value);
        Assert.Equal(2, payload.Count);
    }

    [Fact]
    public async Task AuthenticationConfig_IsDerivedFromWorkLocationsOnly()
    {
        using var harness = CreateHarness();

        var useCase = new GetMyAttendanceAuthenticationConfigUseCase(
            harness.CurrentUser,
            harness.EmployeeLookup,
            harness.LocationLookup,
            Options.Create(new GpsValidationOptions { MaxGpsAccuracyInMeters = MaxGpsAccuracy }));

        var config = await useCase.ExecuteAsync();

        Assert.Equal(2, config.WorkLocations.Count);
        Assert.Equal(AttendanceMethod.GpsOnly, config.AttendanceMethod);
        Assert.Equal("GPS_ONLY", config.AttendanceVerificationMode);
        Assert.True(config.GpsRequired);
        Assert.False(config.QrCodeRequired);
    }

    // ---------------------------------------------------------------------------------------------
    // Regression guards
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public void AuthenticationService_HasNoOrganizationLevelFallbackDependency()
    {
        var parameterTypes = typeof(AttendanceAuthenticationService)
            .GetConstructors()
            .SelectMany(constructor => constructor.GetParameters())
            .Select(parameter => parameter.ParameterType);

        Assert.DoesNotContain(typeof(IOrganizationLookupService), parameterTypes);
    }

    [Fact]
    public void AttendanceUseCases_HaveNoOrganizationLevelFallbackDependency()
    {
        var useCaseTypes = new[]
        {
            typeof(ScanAttendanceUseCase),
            typeof(CheckInUseCase),
            typeof(CheckOutUseCase),
            typeof(GetMyAttendanceAuthenticationConfigUseCase),
            typeof(GetMyWorkLocationsUseCase)
        };

        foreach (var useCaseType in useCaseTypes)
        {
            var parameterTypes = useCaseType
                .GetConstructors()
                .SelectMany(constructor => constructor.GetParameters())
                .Select(parameter => parameter.ParameterType);

            Assert.DoesNotContain(typeof(IOrganizationLookupService), parameterTypes);
        }
    }

    [Fact]
    public async Task ExplicitGpsOnlyLocationOutsideRadius_IsNotReplacedByANearerLocation()
    {
        using var harness = CreateHarness();

        // The reading is on the QR site, but the employee explicitly selected the GPS_ONLY site 200 m away.
        AddLocation(harness.LocationLookup, FarLocationId, harness.EmployeeLookup.OrganizationId, AttendanceMethod.GpsOnly, distanceOffsetMeters: 200);

        var ex = await ExpectScanFailureAsync(harness.Scan, ScanRequest(FarLocationId, distanceMeters: 0, qrToken: null));

        Assert.Equal(AttendanceErrorCodes.OutsideAllowedRadius, ex.Code);
        Assert.Equal(FarLocationId, ex.Data!.WorkLocationId);
        Assert.Empty(await harness.Db.AttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task ExistingStatusAndHistoryEndpoints_StillReturnRecordsWithTheSelectedLocation()
    {
        using var harness = CreateHarness();

        await harness.Scan.ExecuteAsync(ScanRequest(PrimaryLocationId, qrToken: null, action: "CheckIn"));

        var statusUseCase = new GetMyAttendanceStatusUseCase(harness.Repository, harness.CurrentUser, harness.EmployeeLookup);
        var historyUseCase = new GetMyAttendanceHistoryUseCase(harness.Repository, harness.CurrentUser, harness.EmployeeLookup);

        var current = await statusUseCase.ExecuteAsync();
        Assert.NotNull(current);
        Assert.Equal(PrimaryLocationId, current!.WorkLocationId);

        var history = await historyUseCase.ExecuteAsync(null, null);
        Assert.Single(history);
        Assert.Equal(PrimaryLocationId, history[0].WorkLocationId);
    }
}
