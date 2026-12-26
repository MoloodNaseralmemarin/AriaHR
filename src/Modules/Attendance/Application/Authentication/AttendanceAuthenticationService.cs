using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.Exceptions;
using AriaHR.Modules.Attendance.Application.Geofencing;
using AriaHR.Modules.Attendance.Application.Options;
using AriaHR.Shared.Enums;
using AriaHR.Shared.Services;
using Microsoft.Extensions.Options;

namespace AriaHR.Modules.Attendance.Application.Authentication;

/// <summary>
/// Server-side attendance authentication shared by the attendance scan, check-in and check-out endpoints.
/// The selected work location is the single source of truth: it is loaded by id, authorized against the
/// employee's center, and its own verification mode, radius and coordinates decide every step. Order of
/// evaluation is fixed and identical for every caller:
/// resolve and authorize the selected work location → validate the GPS reading →
/// validate the QR code (only when that location requires it) → evaluate the geofence.
/// </summary>
public class AttendanceAuthenticationService : IAttendanceAuthenticationService
{
    private readonly IWorkLocationLookupService _workLocationLookupService;
    private readonly GpsValidationOptions _gpsOptions;

    public AttendanceAuthenticationService(
        IWorkLocationLookupService workLocationLookupService,
        IOptions<GpsValidationOptions> gpsOptions)
    {
        _workLocationLookupService = workLocationLookupService ?? throw new ArgumentNullException(nameof(workLocationLookupService));
        _gpsOptions = gpsOptions?.Value ?? new GpsValidationOptions();
    }

    public async Task<AttendanceAuthenticationResult> AuthenticateAsync(
        Guid organizationId,
        Guid? workLocationId,
        AttendanceGpsInput gps,
        string? qrCodeToken,
        DateTime nowUtc,
        bool requireClientTimestamp = false,
        CancellationToken cancellationToken = default)
    {
        if (organizationId == Guid.Empty)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.EmployeeNotAuthorized,
                "مرکز محل خدمت کارمند مشخص نیست.",
                403);
        }

        gps ??= new AttendanceGpsInput(null, null, null, null);

        DateTime now = NormalizeUtc(nowUtc);

        // The selected work location is resolved first: an unauthorized or inactive location is rejected
        // before any GPS or QR work is done.
        var workLocation = await ResolveSelectedWorkLocationAsync(organizationId, workLocationId, cancellationToken);

        // GPS is mandatory in both supported modes, so it is validated before any mode specific check.
        var reading = ValidateGpsReading(gps, now, requireClientTimestamp);

        bool requiresQr = workLocation.VerificationMode == AttendanceMethod.GpsAndQr;
        string? qrToken = string.IsNullOrWhiteSpace(qrCodeToken) ? null : qrCodeToken.Trim();
        Guid? qrCodeId = null;

        if (requiresQr)
        {
            if (qrToken == null)
            {
                throw new AttendanceScanException(
                    AttendanceErrorCodes.QrCodeRequired,
                    "برای ثبت تردد در این محل کار، اسکن کد QR الزامی است.",
                    400,
                    BuildLocationData(workLocation, reading.AccuracyInMeters, null));
            }

            qrCodeId = await ValidateQrForSelectedLocationAsync(
                organizationId,
                workLocation,
                qrToken,
                now,
                reading,
                cancellationToken);
        }
        else if (qrToken != null)
        {
            // GPS_ONLY means QR scanning is disabled for this work location: a QR code is not a bypass,
            // it is an unnecessary credential and the request is rejected.
            throw new AttendanceScanException(
                AttendanceErrorCodes.QrCodeNotAllowed,
                "ثبت تردد با QR Code در این محل کار مجاز نیست.",
                400,
                BuildLocationData(workLocation, reading.AccuracyInMeters, null));
        }

        var geofence = EvaluateGeofence(reading, workLocation);

        if (geofence.Outcome == GeofenceOutcome.Outside)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.OutsideAllowedRadius,
                "شما خارج از محدوده مجاز محل کار هستید.",
                400,
                BuildLocationData(workLocation, reading.AccuracyInMeters, geofence));
        }

        // The measured position is near the boundary but the reported accuracy cannot prove that the
        // employee is inside. This is not an outside-area error: the employee must retry with a better fix.
        if (geofence.Outcome == GeofenceOutcome.Uncertain)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.LocationAccuracyInsufficient,
                "دقت موقعیت مکانی برای تأیید حضور در محدوده مجاز کافی نیست. لطفاً در فضای باز قرار بگیرید، چند لحظه صبر کنید و دوباره تلاش کنید.",
                400,
                BuildLocationData(workLocation, reading.AccuracyInMeters, geofence));
        }

        return new AttendanceAuthenticationResult(
            requiresQr ? AttendanceMethod.GpsAndQr : AttendanceMethod.GpsOnly,
            workLocation.Id,
            workLocation.Name,
            workLocation.AllowedRadiusInMeters,
            qrCodeId,
            IsQrVerified: requiresQr,
            geofence,
            reading.AccuracyInMeters,
            reading.LocationTimestampUtc);
    }

    private async Task<WorkLocationDetailsDto> ResolveSelectedWorkLocationAsync(
        Guid organizationId,
        Guid? workLocationId,
        CancellationToken cancellationToken)
    {
        if (!workLocationId.HasValue || workLocationId.Value == Guid.Empty)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.WorkLocationRequired,
                "انتخاب محل کار برای ثبت تردد الزامی است.",
                400);
        }

        var workLocation = await _workLocationLookupService.GetWorkLocationByIdAsync(
            workLocationId.Value,
            cancellationToken);

        if (workLocation == null)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.WorkLocationNotFound,
                "محل کار انتخاب شده یافت نشد.",
                404);
        }

        // The employee may only use work locations of the center the employee belongs to. This check is the
        // only authorization rule the current domain model supports: an employee is bound to a center, not to
        // an individual work location.
        if (workLocation.OrganizationId != organizationId)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.WorkLocationAccessDenied,
                "شما مجاز به ثبت تردد در این محل کار نیستید.",
                403);
        }

        if (!workLocation.IsActive)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.WorkLocationInactive,
                "محل کار انتخاب شده غیرفعال است.",
                400,
                BuildLocationData(workLocation, null, null));
        }

        if (!AttendanceVerificationModes.IsSupported(workLocation.VerificationMode))
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.AttendanceMethodInvalid,
                "روش احراز هویت حضور این محل کار پیکربندی نشده است.",
                400,
                BuildLocationData(workLocation, null, null));
        }

        return workLocation;
    }

    /// <summary>
    /// Validates a QR token and binds it to the selected work location. A token that is valid but issued for
    /// another location is rejected, so a QR code can never unlock a different site than the one selected.
    /// </summary>
    private async Task<Guid?> ValidateQrForSelectedLocationAsync(
        Guid organizationId,
        WorkLocationDetailsDto workLocation,
        string qrCodeToken,
        DateTime nowUtc,
        GpsReading reading,
        CancellationToken cancellationToken)
    {
        var qrValidation = await _workLocationLookupService.ValidateQrCodeAsync(
            qrCodeToken,
            organizationId,
            nowUtc,
            cancellationToken);

        if (!qrValidation.IsValid)
        {
            string code = string.IsNullOrWhiteSpace(qrValidation.ErrorCode)
                ? AttendanceErrorCodes.QrCodeInvalid
                : qrValidation.ErrorCode!;

            int status = code switch
            {
                AttendanceErrorCodes.EmployeeNotAuthorized => 403,
                AttendanceErrorCodes.WorkLocationNotFound => 404,
                _ => 400
            };

            throw new AttendanceScanException(
                code,
                qrValidation.ErrorMessage ?? "کد کیوآر معتبر نمی‌باشد.",
                status,
                BuildLocationData(workLocation, reading.AccuracyInMeters, null));
        }

        if (!qrValidation.WorkLocationId.HasValue || qrValidation.WorkLocationId.Value == Guid.Empty)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.WorkLocationNotFound,
                "محل کار مرتبط با کد کیوآر یافت نشد.",
                404,
                BuildLocationData(workLocation, reading.AccuracyInMeters, null));
        }

        if (qrValidation.WorkLocationId.Value != workLocation.Id)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.QrCodeLocationMismatch,
                "کد کیوآر متعلق به محل کار انتخاب شده نیست.",
                400,
                BuildLocationData(workLocation, reading.AccuracyInMeters, null));
        }

        if (qrValidation.OrganizationId.HasValue &&
            qrValidation.OrganizationId.Value != Guid.Empty &&
            qrValidation.OrganizationId.Value != organizationId)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.EmployeeNotAuthorized,
                "کد کیوآر متعلق به مرکز دیگری است.",
                403,
                BuildLocationData(workLocation, reading.AccuracyInMeters, null));
        }

        return qrValidation.QRCodeId;
    }

    private GpsReading ValidateGpsReading(
        AttendanceGpsInput gps,
        DateTime nowUtc,
        bool requireClientTimestamp)
    {
        if (!gps.Latitude.HasValue || !gps.Longitude.HasValue)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.LocationUnavailable,
                "اطلاعات موقعیت مکانی ارسال نشده است. لطفاً دسترسی به موقعیت مکانی را فعال کنید.",
                400);
        }

        double latitude = gps.Latitude.Value;
        double longitude = gps.Longitude.Value;

        if (!GeoDistanceCalculator.IsValidLatitude(latitude) || !GeoDistanceCalculator.IsValidLongitude(longitude))
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.LocationCoordinatesInvalid,
                "مختصات جغرافیایی ارسال شده معتبر نمی‌باشد.",
                400);
        }

        double? reportedAccuracy = gps.AccuracyInMeters;
        if (!reportedAccuracy.HasValue ||
            double.IsNaN(reportedAccuracy.Value) ||
            double.IsInfinity(reportedAccuracy.Value) ||
            reportedAccuracy.Value < 0)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.LocationCoordinatesInvalid,
                "دقت موقعیت مکانی ارسال شده معتبر نمی‌باشد.",
                400);
        }

        double accuracyInMeters = reportedAccuracy.Value;

        // Absolute accuracy admission. Deliberately independent of a location's allowed radius:
        // a small radius says nothing about how precise a consumer GPS fix can be indoors.
        if (accuracyInMeters > _gpsOptions.MaxGpsAccuracyInMeters)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.LocationAccuracyInsufficient,
                "دقت موقعیت مکانی کافی نیست. لطفاً در فضای باز قرار بگیرید و دوباره تلاش کنید.",
                400,
                new AttendanceScanData { GpsAccuracyInMeters = accuracyInMeters });
        }

        DateTime locationTimestampUtc;

        if (!gps.LocationTimestampUtc.HasValue)
        {
            if (requireClientTimestamp)
            {
                throw new AttendanceScanException(
                    AttendanceErrorCodes.LocationTimestampInvalid,
                    "زمان ثبت موقعیت مکانی ارسال نشده است.",
                    400);
            }

            // Older clients do not send a timestamp; the server stamps the reading it just validated.
            locationTimestampUtc = nowUtc;
        }
        else
        {
            locationTimestampUtc = NormalizeUtc(gps.LocationTimestampUtc.Value);

            if (locationTimestampUtc > nowUtc.AddSeconds(_gpsOptions.MaxFutureSkewSeconds))
            {
                throw new AttendanceScanException(
                    AttendanceErrorCodes.LocationTimestampInvalid,
                    "زمان موقعیت مکانی نمی‌تواند در آینده باشد.",
                    400);
            }

            if (locationTimestampUtc < nowUtc.AddSeconds(-_gpsOptions.MaxLocationAgeSeconds))
            {
                throw new AttendanceScanException(
                    AttendanceErrorCodes.LocationDataExpired,
                    "اطلاعات موقعیت مکانی قدیمی است. لطفاً موقعیت خود را به‌روزرسانی کنید.",
                    400);
            }
        }

        return new GpsReading(latitude, longitude, locationTimestampUtc, accuracyInMeters);
    }

    private GeofenceEvaluation EvaluateGeofence(GpsReading reading, WorkLocationDetailsDto workLocation)
    {
        double distanceMeters = GeoDistanceCalculator.CalculateDistanceInMeters(
            reading.Latitude,
            reading.Longitude,
            (double)workLocation.Latitude,
            (double)workLocation.Longitude);

        return GeofenceEvaluator.Evaluate(
            distanceMeters,
            reading.AccuracyInMeters,
            (double)workLocation.AllowedRadiusInMeters);
    }

    private static AttendanceScanData BuildLocationData(
        WorkLocationDetailsDto workLocation,
        double? gpsAccuracyInMeters,
        GeofenceEvaluation? geofence)
    {
        return new AttendanceScanData
        {
            WorkLocationId = workLocation.Id,
            WorkLocationName = workLocation.Name,
            AllowedRadiusInMeters = workLocation.AllowedRadiusInMeters,
            DistanceInMeters = geofence.HasValue ? ToMeters(geofence.Value.DistanceInMeters) : null,
            GpsAccuracyInMeters = gpsAccuracyInMeters,
            GeofenceOutcome = geofence?.Outcome.ToString()
        };
    }

    private static decimal ToMeters(double value)
    {
        return Math.Round((decimal)value, 1, MidpointRounding.AwayFromZero);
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

    private readonly record struct GpsReading(
        double Latitude,
        double Longitude,
        DateTime LocationTimestampUtc,
        double AccuracyInMeters);
}
