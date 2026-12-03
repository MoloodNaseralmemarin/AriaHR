using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.Exceptions;
using AriaHR.Modules.Attendance.Application.Geofencing;
using AriaHR.Modules.Attendance.Application.Options;
using AriaHR.Shared.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AriaHR.Modules.Attendance.Application.Authentication;

/// <summary>
/// Single server-side GPS gate shared by check-in, check-out and the QR scan endpoint.
/// It validates coordinates, accuracy and freshness, then measures the distance and decides geofence
/// membership. Throwing here is what prevents direct API requests from bypassing GPS validation.
/// </summary>
public sealed class GpsReadingValidator
{
    private readonly GpsValidationOptions _options;
    private readonly ILogger<GpsReadingValidator>? _logger;

    public GpsReadingValidator(
        IOptions<GpsValidationOptions>? options = null,
        ILogger<GpsReadingValidator>? logger = null)
    {
        _options = options?.Value ?? new GpsValidationOptions();
        _logger = logger;
    }

    /// <param name="requireLocationTimestamp">
    /// The QR scan endpoint always requires the device location timestamp so stale readings can be
    /// rejected. The legacy check-in/check-out endpoints accept a missing timestamp as "now" for
    /// compatibility, while still rejecting future or stale timestamps when one is sent.
    /// </param>
    public GpsValidationResult Validate(
        GpsReadingInput input,
        WorkLocationDetailsDto workLocation,
        DateTime nowUtc,
        bool requireLocationTimestamp = true)
    {
        if (workLocation == null)
        {
            throw new ArgumentNullException(nameof(workLocation));
        }

        AttendanceScanData? Data(
            double? distanceMeters = null,
            double? gpsAccuracy = null,
            GeofenceEvaluation? geofence = null)
            => AttendanceScanDataFactory.BuildLocationData(
                workLocation.Id,
                workLocation.Name,
                workLocation.AllowedRadiusInMeters,
                distanceMeters,
                gpsAccuracy,
                geofence);

        // A missing reading is how an old client that never acquired GPS looks on the wire. It gets its own
        // stable code and an actionable message instead of a generic validation failure, so the client-first
        // rollout has a clear, expected tail for employees who have not reloaded the app yet.
        if (!input.Latitude.HasValue || !input.Longitude.HasValue)
        {
            _logger?.LogWarning(
                "Attendance rejected with {ErrorCode}: the client sent no GPS reading. WorkLocationId={WorkLocationId}",
                AttendanceErrorCodes.GpsRequired,
                workLocation.Id);

            throw new AttendanceScanException(
                AttendanceErrorCodes.GpsRequired,
                "برنامه شما اطلاعات موقعیت مکانی (GPS) را ارسال نکرده است. لطفاً برنامه را ببندید و دوباره باز کنید تا نسخه جدید بارگذاری شود، دسترسی موقعیت مکانی را فعال کنید و مجدداً تلاش کنید.",
                400,
                Data());
        }

        double latitude = (double)input.Latitude.Value;
        double longitude = (double)input.Longitude.Value;

        if (!GeoDistanceCalculator.IsValidLatitude(latitude) || !GeoDistanceCalculator.IsValidLongitude(longitude))
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.LocationCoordinatesInvalid,
                "مختصات جغرافیایی ارسال شده معتبر نمی‌باشد.",
                400,
                Data(gpsAccuracy: input.AccuracyInMeters));
        }

        double? reportedAccuracy = input.AccuracyInMeters;
        if (!reportedAccuracy.HasValue)
        {
            _logger?.LogWarning(
                "Attendance rejected with {ErrorCode}: the client sent GPS coordinates without accuracy. WorkLocationId={WorkLocationId}",
                AttendanceErrorCodes.GpsRequired,
                workLocation.Id);

            throw new AttendanceScanException(
                AttendanceErrorCodes.GpsRequired,
                "اطلاعات دقت موقعیت مکانی (GPS) ارسال نشده است. لطفاً برنامه را ببندید و دوباره باز کنید تا نسخه جدید بارگذاری شود و مجدداً تلاش کنید.",
                400,
                Data(gpsAccuracy: reportedAccuracy));
        }

        if (double.IsNaN(reportedAccuracy.Value) ||
            double.IsInfinity(reportedAccuracy.Value) ||
            reportedAccuracy.Value < 0)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.LocationCoordinatesInvalid,
                "دقت موقعیت مکانی ارسال شده معتبر نمی‌باشد.",
                400,
                Data(gpsAccuracy: reportedAccuracy));
        }

        double accuracyInMeters = reportedAccuracy.Value;

        // Gate R1: absolute accuracy admission. This is intentionally independent of the allowed radius;
        // a work location's 10 m radius says nothing about how precise a consumer GPS fix can be indoors.
        if (accuracyInMeters > _options.MaxGpsAccuracyInMeters)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.LocationAccuracyInsufficient,
                "دقت موقعیت مکانی کافی نیست. لطفاً در فضای باز قرار بگیرید و دوباره تلاش کنید.",
                400,
                Data(gpsAccuracy: accuracyInMeters));
        }

        DateTime locationTimestampUtc;

        if (!input.LocationTimestampUtc.HasValue)
        {
            if (requireLocationTimestamp)
            {
                throw new AttendanceScanException(
                    AttendanceErrorCodes.LocationTimestampInvalid,
                    "زمان ثبت موقعیت مکانی ارسال نشده است.",
                    400,
                    Data());
            }

            locationTimestampUtc = nowUtc;
        }
        else
        {
            locationTimestampUtc = NormalizeUtc(input.LocationTimestampUtc.Value);

            if (locationTimestampUtc > nowUtc.AddSeconds(_options.MaxFutureSkewSeconds))
            {
                throw new AttendanceScanException(
                    AttendanceErrorCodes.LocationTimestampInvalid,
                    "زمان موقعیت مکانی نمی‌تواند در آینده باشد.",
                    400);
            }

            if (locationTimestampUtc < nowUtc.AddSeconds(-_options.MaxLocationAgeSeconds))
            {
                throw new AttendanceScanException(
                    AttendanceErrorCodes.LocationDataExpired,
                    "اطلاعات موقعیت مکانی قدیمی است. لطفاً موقعیت خود را به‌روزرسانی کنید.",
                    400);
            }
        }

        // Gate R2: uncertainty-aware geofence membership. The decision boundary stays the work
        // location's allowed radius; the reported accuracy is only a capped uncertainty credit.
        double distanceMeters = GeoDistanceCalculator.CalculateDistanceInMeters(
            latitude,
            longitude,
            (double)workLocation.Latitude,
            (double)workLocation.Longitude);

        double allowedRadius = (double)workLocation.AllowedRadiusInMeters;
        var geofence = GeofenceEvaluator.Evaluate(
            distanceMeters,
            accuracyInMeters,
            allowedRadius,
            _options.MaxAssumedUncertaintyMeters);

        // Coordinates are never logged; only the derived geofence facts are.
        _logger?.LogInformation(
            "Attendance geofence evaluated: distance={DistanceMeters:F1}m accuracy={AccuracyMeters:F1}m uncertaintyCredit={UncertaintyCreditMeters:F1}m effectiveDistance={EffectiveDistanceMeters:F1}m radius={AllowedRadiusMeters:F1}m outcome={GeofenceOutcome}",
            geofence.DistanceInMeters,
            accuracyInMeters,
            geofence.UncertaintyCreditMeters,
            geofence.EffectiveDistanceInMeters,
            allowedRadius,
            geofence.Outcome);

        if (geofence.Outcome == GeofenceOutcome.Outside)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.OutsideAllowedRadius,
                "شما خارج از محدوده مجاز محل کار هستید.",
                400,
                Data(distanceMeters, accuracyInMeters, geofence));
        }

        return new GpsValidationResult(
            new GpsReading(latitude, longitude, locationTimestampUtc, accuracyInMeters),
            distanceMeters,
            geofence);
    }

    private static DateTime NormalizeUtc(DateTime value)
    {
        return value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };
    }
}
