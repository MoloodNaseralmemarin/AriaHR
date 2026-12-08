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
/// The verification method is always the one stored on the work location that is being authenticated
/// against - never a value sent by the client. Order of evaluation is fixed and identical for every caller:
/// validate the GPS reading → validate the QR code (only when the location requires it) →
/// resolve the work location → evaluate the geofence.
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

        // GPS is required by both supported modes, so it is validated before anything else.
        var reading = ValidateGpsReading(gps, now, requireClientTimestamp);

        // A supplied QR code selects the work location; without one the location is resolved by geofence.
        return string.IsNullOrWhiteSpace(qrCodeToken)
            ? await AuthenticateWithGpsOnlyAsync(organizationId, reading, cancellationToken)
            : await AuthenticateWithQrAsync(organizationId, reading, qrCodeToken!, now, cancellationToken);
    }

    private async Task<AttendanceAuthenticationResult> AuthenticateWithQrAsync(
        Guid organizationId,
        GpsReading reading,
        string qrCodeToken,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        // QR authenticity, enabled state, mode, expiration, rotation window and center ownership.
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

        if (!AttendanceVerificationModes.IsSupported(workLocation.VerificationMode))
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.InvalidRequest,
                "روش احراز هویت حضور این محل کار پیکربندی نشده است.",
                400);
        }

        // GPS_ONLY means QR scanning is completely disabled for this work location: a QR code is not a
        // bypass, it is an unnecessary credential and the request is rejected.
        if (workLocation.VerificationMode == AttendanceMethod.GpsOnly)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.QrCodeNotAllowed,
                "ثبت تردد با QR Code در این محل کار مجاز نیست.",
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

        var gpsOnlyInside = candidates
            .Where(candidate =>
                candidate.Location.VerificationMode == AttendanceMethod.GpsOnly &&
                candidate.Evaluation.Outcome != GeofenceOutcome.Outside)
            .OrderBy(candidate => candidate.Evaluation.DistanceInMeters)
            .ThenBy(candidate => candidate.Location.Id)
            .FirstOrDefault();

        if (gpsOnlyInside.Location != null)
        {
            return new AttendanceAuthenticationResult(
                AttendanceMethod.GpsOnly,
                gpsOnlyInside.Location.Id,
                gpsOnlyInside.Location.Name,
                gpsOnlyInside.Location.AllowedRadiusInMeters,
                QrCodeId: null,
                IsQrVerified: false,
                gpsOnlyInside.Evaluation,
                reading.AccuracyInMeters,
                reading.LocationTimestampUtc);
        }

        // The employee is inside a location that is configured for QR_CODE_AND_GPS, so GPS alone is not
        // sufficient there. This must be reported even though no QR code was supplied.
        var qrRequired = candidates
            .Where(candidate =>
                candidate.Location.VerificationMode == AttendanceMethod.GpsAndQr &&
                candidate.Evaluation.Outcome != GeofenceOutcome.Outside)
            .OrderBy(candidate => candidate.Evaluation.DistanceInMeters)
            .ThenBy(candidate => candidate.Location.Id)
            .FirstOrDefault();

        if (qrRequired.Location != null)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.QrCodeRequired,
                "برای ثبت تردد در این محل کار، اسکن کد QR الزامی است.",
                400,
                BuildLocationData(qrRequired.Location, reading, qrRequired.Evaluation));
        }

        var unsupported = candidates
            .Where(candidate =>
                !AttendanceVerificationModes.IsSupported(candidate.Location.VerificationMode) &&
                candidate.Evaluation.Outcome != GeofenceOutcome.Outside)
            .FirstOrDefault();

        if (unsupported.Location != null)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.InvalidRequest,
                "روش احراز هویت حضور این محل کار پیکربندی نشده است.",
                400,
                BuildLocationData(unsupported.Location, reading, unsupported.Evaluation));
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
