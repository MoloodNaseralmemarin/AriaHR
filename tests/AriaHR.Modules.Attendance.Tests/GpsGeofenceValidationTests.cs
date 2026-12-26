using AriaHR.Modules.Attendance.Application;
using AriaHR.Modules.Attendance.Application.Authentication;
using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.Exceptions;
using AriaHR.Modules.Attendance.Application.Geofencing;
using AriaHR.Modules.Attendance.Application.Options;
using AriaHR.Shared.Enums;
using AriaHR.Shared.Services;
using Microsoft.Extensions.Options;
using Xunit;

namespace AriaHR.Modules.Attendance.Tests;

/// <summary>
/// GPS validation scenarios for small (2 m / 5 m) and larger geofences. These tests exercise the single
/// authoritative validation path in <see cref="AttendanceAuthenticationService"/> and the pure
/// geofence decision in <see cref="GeofenceEvaluator"/>.
/// </summary>
public class GpsGeofenceValidationTests
{
    private const decimal SiteLatitude = 35.689200m;
    private const decimal SiteLongitude = 51.389000m;
    private const decimal MetersPerDegreeLatitude = (decimal)(6_371_000d * Math.PI / 180d);

    private static readonly Guid WorkLocationId = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000001");
    private static readonly Guid OrganizationId = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000002");
    private static readonly DateTime NowUtc = new(2026, 12, 26, 10, 0, 0, DateTimeKind.Utc);

    private sealed class FakeWorkLocationLookupService : IWorkLocationLookupService
    {
        public decimal AllowedRadiusMeters { get; set; } = 5m;

        public Task<WorkLocationDetailsDto?> GetWorkLocationByIdAsync(
            Guid workLocationId,
            CancellationToken cancellationToken = default)
        {
            if (workLocationId != WorkLocationId)
            {
                return Task.FromResult<WorkLocationDetailsDto?>(null);
            }

            return Task.FromResult<WorkLocationDetailsDto?>(new WorkLocationDetailsDto(
                WorkLocationId,
                OrganizationId,
                "Test Site",
                SiteLatitude,
                SiteLongitude,
                AllowedRadiusMeters,
                true,
                false,
                5,
                AttendanceMethod.GpsOnly));
        }

        public Task<IReadOnlyList<WorkLocationDetailsDto>> GetActiveWorkLocationsForOrganizationAsync(
            Guid organizationId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<WorkLocationDetailsDto>>(
                new List<WorkLocationDetailsDto>());
        }

        public Task<QrCodeValidationResultDto> ValidateQrCodeAsync(
            string qrCodeToken,
            Guid? expectedOrganizationId = null,
            DateTime? nowUtc = null,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new QrCodeValidationResultDto(
                true,
                null,
                null,
                WorkLocationId,
                OrganizationId,
                "Static",
                null));
        }
    }

    private static decimal LatitudeOffsetFor(double distanceMeters)
    {
        return (decimal)distanceMeters / MetersPerDegreeLatitude;
    }

    private static AttendanceGpsInput GpsReading(
        double distanceMeters,
        double? accuracyMeters = 1,
        DateTime? timestamp = null,
        double? latitude = null,
        double? longitude = null)
    {
        return new AttendanceGpsInput(
            latitude ?? (double)(SiteLatitude + LatitudeOffsetFor(distanceMeters)),
            longitude ?? (double)SiteLongitude,
            accuracyMeters,
            timestamp ?? NowUtc);
    }

    private static AttendanceAuthenticationService CreateService(
        decimal allowedRadiusMeters = 5m,
        double maxGpsAccuracyMeters = 100)
    {
        var lookup = new FakeWorkLocationLookupService { AllowedRadiusMeters = allowedRadiusMeters };
        var options = Options.Create(new GpsValidationOptions
        {
            MaxGpsAccuracyInMeters = maxGpsAccuracyMeters,
            MaxLocationAgeSeconds = 120,
            MaxFutureSkewSeconds = 30
        });

        return new AttendanceAuthenticationService(lookup, options);
    }

    private static Task<AttendanceAuthenticationResult> AuthenticateAsync(
        AttendanceAuthenticationService service,
        AttendanceGpsInput gps)
    {
        return service.AuthenticateAsync(
            OrganizationId,
            WorkLocationId,
            gps,
            qrCodeToken: null,
            nowUtc: NowUtc,
            requireClientTimestamp: true);
    }

    // ---------------------------------------------------------------------------------------------
    // Distance calculation
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public void GeoDistance_UsesCorrectEarthRadiusAndMeterConversion()
    {
        double oneDegree = GeoDistanceCalculator.CalculateDistanceInMeters(0, 0, 1, 0);

        // 6 371 000 m * pi / 180 = 111 194.93 m per degree of latitude.
        Assert.InRange(oneDegree, 111_194.9, 111_195.0);
    }

    [Fact]
    public void GeoDistance_FiveMeterOffsetFromWorkLocation_IsFiveMeters()
    {
        double latitude = (double)(SiteLatitude + LatitudeOffsetFor(5));

        double distance = GeoDistanceCalculator.CalculateDistanceInMeters(
            latitude,
            (double)SiteLongitude,
            (double)SiteLatitude,
            (double)SiteLongitude);

        Assert.Equal(5, distance, 4);
    }

    [Fact]
    public void GeoDistance_IsSymmetricAndZeroForSamePoint()
    {
        double a = GeoDistanceCalculator.CalculateDistanceInMeters(35.6892, 51.389, 35.68925, 51.38907);
        double b = GeoDistanceCalculator.CalculateDistanceInMeters(35.68925, 51.38907, 35.6892, 51.389);

        Assert.Equal(0, GeoDistanceCalculator.CalculateDistanceInMeters(35.6892, 51.389, 35.6892, 51.389));
        Assert.Equal(a, b, 6);
    }

    [Fact]
    public void GeoDistance_SwappedLatitudeAndLongitude_IsFarAway()
    {
        double distance = GeoDistanceCalculator.CalculateDistanceInMeters(
            (double)SiteLongitude,
            (double)SiteLatitude,
            (double)SiteLatitude,
            (double)SiteLongitude);

        Assert.True(distance > 1_000_000);
    }

    [Theory]
    [InlineData(90, 180, true, true)]
    [InlineData(-90, -180, true, true)]
    [InlineData(91, 0, false, true)]
    [InlineData(-91, 0, false, true)]
    [InlineData(0, 181, true, false)]
    [InlineData(0, -181, true, false)]
    [InlineData(double.NaN, 0, false, true)]
    [InlineData(0, double.NaN, true, false)]
    public void CoordinateValidation_RejectsOutOfRangeAndNaN(
        double latitude,
        double longitude,
        bool validLatitude,
        bool validLongitude)
    {
        Assert.Equal(validLatitude, GeoDistanceCalculator.IsValidLatitude(latitude));
        Assert.Equal(validLongitude, GeoDistanceCalculator.IsValidLongitude(longitude));
    }

    // ---------------------------------------------------------------------------------------------
    // Geofence decision (three-way, accuracy as uncertainty radius)
    // ---------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(2.0, 1.0, 0.5, GeofenceOutcome.Inside)]      // 2 m radius, 1 m away, sufficient accuracy
    [InlineData(2.0, 3.0, 0.5, GeofenceOutcome.Outside)]     // 2 m radius, 3 m away, sufficient accuracy
    [InlineData(5.0, 3.0, 1.0, GeofenceOutcome.Inside)]      // 5 m radius, 3 m away, sufficient accuracy
    [InlineData(5.0, 7.0, 1.5, GeofenceOutcome.Outside)]     // 5 m radius, 7 m away, sufficient accuracy
    [InlineData(5.0, 3.0, 8.0, GeofenceOutcome.Uncertain)]   // 5 m radius, 3 m away, 8 m accuracy
    [InlineData(100.0, 50.0, 10.0, GeofenceOutcome.Inside)]
    [InlineData(100.0, 120.0, 10.0, GeofenceOutcome.Outside)]
    public void Geofence_RequiredScenarios(
        double radiusMeters,
        double distanceMeters,
        double accuracyMeters,
        GeofenceOutcome expected)
    {
        var evaluation = GeofenceEvaluator.Evaluate(distanceMeters, accuracyMeters, radiusMeters);

        Assert.Equal(expected, evaluation.Outcome);
        Assert.Equal(distanceMeters, evaluation.DistanceInMeters);
        Assert.Equal(accuracyMeters, evaluation.GpsAccuracyInMeters);
        Assert.Equal(radiusMeters, evaluation.AllowedRadiusInMeters);
    }

    [Theory]
    [InlineData(5.0, 0.0, 5.0, GeofenceOutcome.Inside)]       // exact boundary with no uncertainty
    [InlineData(5.0001, 0.0, 5.0, GeofenceOutcome.Outside)]
    [InlineData(4.0, 1.0, 5.0, GeofenceOutcome.Inside)]       // worst case exactly on the boundary
    [InlineData(4.0, 1.01, 5.0, GeofenceOutcome.Uncertain)]
    [InlineData(6.0, 1.0, 5.0, GeofenceOutcome.Uncertain)]    // best case exactly on the boundary
    [InlineData(6.001, 1.0, 5.0, GeofenceOutcome.Outside)]
    [InlineData(0.0, 0.0, 2.0, GeofenceOutcome.Inside)]
    [InlineData(0.0, 2.0, 2.0, GeofenceOutcome.Inside)]
    [InlineData(0.0, 2.01, 2.0, GeofenceOutcome.Uncertain)]
    public void Geofence_ExactBoundaryConditions(
        double distanceMeters,
        double accuracyMeters,
        double radiusMeters,
        GeofenceOutcome expected)
    {
        var evaluation = GeofenceEvaluator.Evaluate(distanceMeters, accuracyMeters, radiusMeters);

        Assert.Equal(expected, evaluation.Outcome);
    }

    [Theory]
    [InlineData(1.0, GeofenceOutcome.Inside)]
    [InlineData(5.0, GeofenceOutcome.Inside)]
    [InlineData(10.0, GeofenceOutcome.Uncertain)]
    [InlineData(20.0, GeofenceOutcome.Uncertain)]
    [InlineData(50.0, GeofenceOutcome.Uncertain)]
    [InlineData(100.0, GeofenceOutcome.Uncertain)]
    public void Geofence_AccuracyValues_AreTreatedAsUncertaintyNotRadius(
        double accuracyMeters,
        GeofenceOutcome expected)
    {
        // At the exact work location (0 m) a 5 m radius is only definitely inside when the accuracy fits inside.
        var evaluation = GeofenceEvaluator.Evaluate(0.0, accuracyMeters, 5.0);

        Assert.Equal(expected, evaluation.Outcome);
    }

    [Fact]
    public void Geofence_RejectsInvalidInputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => GeofenceEvaluator.Evaluate(-1, 1, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => GeofenceEvaluator.Evaluate(1, -1, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => GeofenceEvaluator.Evaluate(1, 1, -5));
        Assert.Throws<ArgumentOutOfRangeException>(() => GeofenceEvaluator.Evaluate(double.NaN, 1, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => GeofenceEvaluator.Evaluate(1, double.PositiveInfinity, 5));
    }

    // ---------------------------------------------------------------------------------------------
    // Full authentication pipeline
    // ---------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(2, 1, 0.5)]
    [InlineData(5, 3, 1.0)]
    [InlineData(100, 50, 10.0)]
    public async Task Authenticate_DefinitelyInside_IsAccepted(
        double radiusMeters,
        double distanceMeters,
        double accuracyMeters)
    {
        var service = CreateService((decimal)radiusMeters);

        var result = await AuthenticateAsync(service, GpsReading(distanceMeters, accuracyMeters));

        Assert.Equal(GeofenceOutcome.Inside, result.Geofence.Outcome);
        Assert.True(result.IsWithinGeofence);
        Assert.Equal((decimal)radiusMeters, result.AllowedRadiusInMeters);
    }

    [Theory]
    [InlineData(2, 3, 0.5)]
    [InlineData(5, 7, 1.5)]
    [InlineData(100, 120, 10.0)]
    public async Task Authenticate_DefinitelyOutside_IsRejectedAsOutside(
        double radiusMeters,
        double distanceMeters,
        double accuracyMeters)
    {
        var service = CreateService((decimal)radiusMeters);

        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() =>
            AuthenticateAsync(service, GpsReading(distanceMeters, accuracyMeters)));

        Assert.Equal(AttendanceErrorCodes.OutsideAllowedRadius, ex.Code);
        Assert.Equal("Outside", ex.Data!.GeofenceOutcome);
    }

    [Fact]
    public async Task Authenticate_UncertainAccuracy_IsRejectedAsAccuracyNotOutside()
    {
        // Required scenario: 5 m radius, 3 m distance, 8 m GPS accuracy.
        var service = CreateService(5m);

        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() =>
            AuthenticateAsync(service, GpsReading(3, 8)));

        Assert.Equal(AttendanceErrorCodes.LocationAccuracyInsufficient, ex.Code);
        Assert.NotEqual(AttendanceErrorCodes.OutsideAllowedRadius, ex.Code);
        Assert.Equal("Uncertain", ex.Data!.GeofenceOutcome);
        Assert.Equal(8, ex.Data.GpsAccuracyInMeters);
        Assert.Equal(5m, ex.Data.AllowedRadiusInMeters);
        Assert.Equal("دقت موقعیت مکانی برای تأیید حضور در محدوده مجاز کافی نیست. لطفاً در فضای باز قرار بگیرید، چند لحظه صبر کنید و دوباره تلاش کنید.", ex.Message);
    }

    [Fact]
    public async Task Authenticate_StaleReading_IsRejectedAsExpiredNotOutside()
    {
        // Required scenario: 5 m radius, 3 m distance, stale timestamp.
        var service = CreateService(5m);

        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() =>
            AuthenticateAsync(service, GpsReading(3, 1, timestamp: NowUtc.AddMinutes(-10))));

        Assert.Equal(AttendanceErrorCodes.LocationDataExpired, ex.Code);
        Assert.NotEqual(AttendanceErrorCodes.OutsideAllowedRadius, ex.Code);
    }

    [Fact]
    public async Task Authenticate_FutureTimestamp_IsRejected()
    {
        var service = CreateService(5m);

        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() =>
            AuthenticateAsync(service, GpsReading(1, 1, timestamp: NowUtc.AddSeconds(31))));

        Assert.Equal(AttendanceErrorCodes.LocationTimestampInvalid, ex.Code);
    }

    [Fact]
    public async Task Authenticate_SmallFutureSkewWithinLimit_IsAccepted()
    {
        var service = CreateService(5m);

        var result = await AuthenticateAsync(service, GpsReading(1, 1, timestamp: NowUtc.AddSeconds(30)));

        Assert.Equal(GeofenceOutcome.Inside, result.Geofence.Outcome);
    }

    [Fact]
    public async Task Authenticate_MissingCoordinates_IsRejectedAsLocationUnavailable()
    {
        var service = CreateService();

        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() =>
            AuthenticateAsync(service, new AttendanceGpsInput(null, null, 1, NowUtc)));

        Assert.Equal(AttendanceErrorCodes.LocationUnavailable, ex.Code);
    }

    [Theory]
    [InlineData(91.0, 51.389)]
    [InlineData(-91.0, 51.389)]
    [InlineData(35.6892, 181.0)]
    [InlineData(35.6892, -181.0)]
    [InlineData(double.NaN, 51.389)]
    [InlineData(35.6892, double.NaN)]
    public async Task Authenticate_InvalidCoordinates_AreRejected(double latitude, double longitude)
    {
        var service = CreateService();

        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() =>
            AuthenticateAsync(service, GpsReading(0, 1, latitude: latitude, longitude: longitude)));

        Assert.Equal(AttendanceErrorCodes.LocationCoordinatesInvalid, ex.Code);
    }

    [Fact]
    public async Task Authenticate_SwappedLatitudeAndLongitude_IsOutside()
    {
        var service = CreateService(5m);

        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() =>
            AuthenticateAsync(service, GpsReading(
                0,
                1,
                latitude: (double)SiteLongitude,
                longitude: (double)SiteLatitude)));

        Assert.Equal(AttendanceErrorCodes.OutsideAllowedRadius, ex.Code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public async Task Authenticate_MissingOrInvalidAccuracy_IsRejectedAsInvalidCoordinates(double? accuracy)
    {
        var service = CreateService();

        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() =>
            AuthenticateAsync(service, GpsReading(1, accuracy)));

        Assert.Equal(AttendanceErrorCodes.LocationCoordinatesInvalid, ex.Code);
    }

    [Fact]
    public async Task Authenticate_AccuracyAboveAdmissionLimit_IsRejectedAsAccuracyInsufficient()
    {
        var service = CreateService(5m, maxGpsAccuracyMeters: 100);

        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() =>
            AuthenticateAsync(service, GpsReading(0, 150)));

        Assert.Equal(AttendanceErrorCodes.LocationAccuracyInsufficient, ex.Code);
        Assert.Equal(150, ex.Data!.GpsAccuracyInMeters);
    }

    [Fact]
    public async Task Authenticate_ReadingFromSecondDeviceWithBetterAccuracy_ResolvesUncertainty()
    {
        // Device A reports 8 m accuracy from 3 m away (uncertain); device B reports 1 m accuracy
        // from the same position. The server decision depends only on the reading, never on device identity.
        var service = CreateService(5m);

        var first = await Assert.ThrowsAsync<AttendanceScanException>(() =>
            AuthenticateAsync(service, GpsReading(3, 8)));
        Assert.Equal(AttendanceErrorCodes.LocationAccuracyInsufficient, first.Code);

        var second = await AuthenticateAsync(service, GpsReading(3, 1));
        Assert.Equal(GeofenceOutcome.Inside, second.Geofence.Outcome);
    }

    [Fact]
    public async Task Authenticate_SameReadingDifferentAccuracy_ClassifiesInsideAndUncertain()
    {
        var service = CreateService(5m);

        var precise = await AuthenticateAsync(service, GpsReading(3, 1));
        var noisy = await Assert.ThrowsAsync<AttendanceScanException>(() =>
            AuthenticateAsync(service, GpsReading(3, 8)));

        Assert.Equal(GeofenceOutcome.Inside, precise.Geofence.Outcome);
        Assert.Equal(AttendanceErrorCodes.LocationAccuracyInsufficient, noisy.Code);
    }

    [Fact]
    public async Task Authenticate_RadiusIsNeverIncreasedByAccuracy()
    {
        var service = CreateService(5m);

        // 20 m away with 10 m accuracy: best case 10 m is still outside the 5 m radius.
        var outside = await Assert.ThrowsAsync<AttendanceScanException>(() =>
            AuthenticateAsync(service, GpsReading(20, 10)));

        Assert.Equal(AttendanceErrorCodes.OutsideAllowedRadius, outside.Code);
        Assert.Equal(5m, outside.Data!.AllowedRadiusInMeters);

        // 20 m away with 20 m accuracy: the uncertainty reaches the fence, but that must never be
        // accepted as inside by enlarging the radius. It is rejected as accuracy insufficient.
        var uncertain = await Assert.ThrowsAsync<AttendanceScanException>(() =>
            AuthenticateAsync(service, GpsReading(20, 20)));

        Assert.Equal(AttendanceErrorCodes.LocationAccuracyInsufficient, uncertain.Code);
        Assert.Equal(5m, uncertain.Data!.AllowedRadiusInMeters);
    }
}
