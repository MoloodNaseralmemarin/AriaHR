using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.Exceptions;
using AriaHR.Modules.Attendance.Application.Geofencing;
using AriaHR.Modules.Attendance.Application.Options;
using AriaHR.Shared.Enums;
using AriaHR.Shared.Services;
using Microsoft.Extensions.Options;

namespace AriaHR.Modules.Attendance.Application.Authentication;

/// <summary>
/// Server-side attendance authentication shared by check-in, check-out and the QR scan endpoint.
/// Order of evaluation is fixed and identical for every caller:
/// resolve the center method → validate the GPS reading → validate the QR code (only when the center requires it)
/// → resolve the work location → evaluate the geofence.
/// </summary>
public class AttendanceAuthenticationService : IAttendanceAuthenticationService
{
    private readonly IOrganizationLookupService _organizationLookupService;
    private readonly IWorkLocationLookupService _workLocationLookupService;
    private readonly GpsValidationOptions _gpsOptions;

    public AttendanceAuthenticationService(
        IOrganizationLookupService organizationLookupService,
        IWorkLocationLookupService workLocationLookupService,
        IOptions<GpsValidationOptions> gpsOptions)
    {
        _organizationLookupService = organizationLookupService ?? throw new ArgumentNullException(nameof(organizationLookupService));
        _workLocationLookupService = workLocationLookupService ?? throw new ArgumentNullException(nameof(workLocationLookupService));
        _gpsOptions = gpsOptions?.Value ?? new GpsValidationOptions();
    }

    public async Task<AttendanceAuthenticationResult> AuthenticateAsync(
        Guid organizationId,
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

        // The attendance method always comes from the employee's center. A client supplied method is never read.
        var attendanceMethod = await _organizationLookupService.GetAttendanceMethodAsync(organizationId, cancellationToken);
        if (attendanceMethod != AttendanceMethod.GpsOnly && attendanceMethod != AttendanceMethod.GpsAndQr)
        {
            // Fail closed: an unknown or legacy configuration must never be treated as "no checks required".
            throw new AttendanceScanException(
                AttendanceErrorCodes.InvalidRequest,
                "روش احراز هویت حضور برای این مرکز پیکربندی نشده است.",
                400);
        }

        DateTime now = NormalizeUtc(nowUtc);

        // 1) GPS is validated first and is required by both methods.
        var reading = ValidateGpsReading(gps, now, requireClientTimestamp);

        // 2) Then the method-specific authentication.
        if (attendanceMethod == AttendanceMethod.GpsAndQr)
        {
            return await AuthenticateWithQrAsync(organizationId, reading, qrCodeToken, now, cancellationToken);
        }

        if (!string.IsNullOrWhiteSpace(qrCodeToken))
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.QrCodeNotAllowed,
                "ثبت تردد با QR Code در این مرکز مجاز نیست.",
                400);
        }

        return await AuthenticateWithGpsOnlyAsync(organizationId, reading, cancellationToken);
    }

    private async Task<AttendanceAuthenticationResult> AuthenticateWithQrAsync(
        Guid organizationId,
        GpsReading reading,
        string? qrCodeToken,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(qrCodeToken))
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.QrCodeRequired,
                "برای ثبت تردد در این مرکز، اسکن کد QR الزامی است.",
                400);
        }

        // QR authenticity, enabled state, mode, expiration and center ownership.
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
                status);
        }

        if (!qrValidation.WorkLocationId.HasValue || qrValidation.WorkLocationId.Value == Guid.Empty)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.WorkLocationNotFound,
                "محل کار مرتبط با کد کیوآر یافت نشد.",
                404);
        }

        if (qrValidation.OrganizationId.HasValue &&
            qrValidation.OrganizationId.Value != Guid.Empty &&
            qrValidation.OrganizationId.Value != organizationId)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.EmployeeNotAuthorized,
                "کد کیوآر متعلق به مرکز دیگری است.",
                403);
        }

        var workLocation = await _workLocationLookupService.GetWorkLocationByIdAsync(
            qrValidation.WorkLocationId.Value,
            cancellationToken);

        if (workLocation == null)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.WorkLocationNotFound,
                "محل کار مرتبط با کد کیوآر یافت نشد.",
                404);
        }

        if (workLocation.OrganizationId != organizationId)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.EmployeeNotAuthorized,
                "شما مجاز به ثبت تردد در این محل کار نیستید.",
                403);
        }

        if (!workLocation.IsActive)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.WorkLocationInactive,
                "محل کار مورد نظر غیرفعال است.",
                400,
                BuildLocationData(workLocation, reading, null));
        }

        var geofence = EvaluateGeofence(reading, workLocation);

        if (geofence.Outcome == GeofenceOutcome.Outside)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.OutsideAllowedRadius,
                "شما خارج از محدوده مجاز محل کار هستید.",
                400,
                BuildLocationData(workLocation, reading, geofence));
        }

        return new AttendanceAuthenticationResult(
            AttendanceMethod.GpsAndQr,
            workLocation.Id,
            workLocation.Name,
            workLocation.AllowedRadiusInMeters,
            qrValidation.QRCodeId,
            IsQrVerified: true,
            geofence,
            reading.AccuracyInMeters,
            reading.LocationTimestampUtc);
    }

    private async Task<AttendanceAuthenticationResult> AuthenticateWithGpsOnlyAsync(
        Guid organizationId,
        GpsReading reading,
        CancellationToken cancellationToken)
    {
        var locations = await _workLocationLookupService.GetActiveWorkLocationsForOrganizationAsync(
            organizationId,
            cancellationToken);

        var candidates = locations
            .Where(location => location.OrganizationId == organizationId)
            .Select(location => (Location: location, Evaluation: EvaluateGeofence(reading, location)))
            .ToList();

        if (candidates.Count == 0)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.WorkLocationNotFound,
                "محل کار فعالی برای این مرکز ثبت نشده است.",
                404);
        }

        var accepted = candidates
            .Where(candidate => candidate.Evaluation.Outcome != GeofenceOutcome.Outside)
            .OrderBy(candidate => candidate.Evaluation.DistanceInMeters)
            .ThenBy(candidate => candidate.Location.Id)
            .FirstOrDefault();

        if (accepted.Location != null)
        {
            return new AttendanceAuthenticationResult(
                AttendanceMethod.GpsOnly,
                accepted.Location.Id,
                accepted.Location.Name,
                accepted.Location.AllowedRadiusInMeters,
                QrCodeId: null,
                IsQrVerified: false,
                accepted.Evaluation,
                reading.AccuracyInMeters,
                reading.LocationTimestampUtc);
        }

        var nearest = candidates
            .OrderBy(candidate => candidate.Evaluation.EffectiveDistanceInMeters)
            .ThenBy(candidate => candidate.Location.Id)
            .First();

        throw new AttendanceScanException(
            AttendanceErrorCodes.OutsideAllowedRadius,
            "شما خارج از محدوده مجاز محل کار هستید.",
            400,
            BuildLocationData(nearest.Location, reading, nearest.Evaluation));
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
            (double)workLocation.AllowedRadiusInMeters,
            _gpsOptions.MaxAssumedUncertaintyMeters);
    }

    private static AttendanceScanData BuildLocationData(
        WorkLocationDetailsDto workLocation,
        GpsReading reading,
        GeofenceEvaluation? geofence)
    {
        return new AttendanceScanData
        {
            WorkLocationId = workLocation.Id,
            WorkLocationName = workLocation.Name,
            AllowedRadiusInMeters = workLocation.AllowedRadiusInMeters,
            DistanceInMeters = geofence.HasValue ? ToMeters(geofence.Value.DistanceInMeters) : null,
            GpsAccuracyInMeters = reading.AccuracyInMeters,
            EffectiveDistanceMeters = geofence.HasValue ? ToMeters(geofence.Value.EffectiveDistanceInMeters) : null,
            UncertaintyCreditMeters = geofence?.UncertaintyCreditMeters,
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
