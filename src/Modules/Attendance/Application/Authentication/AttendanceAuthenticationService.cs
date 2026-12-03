using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.Exceptions;
using AriaHR.Shared.Enums;
using AriaHR.Shared.Services;

namespace AriaHR.Modules.Attendance.Application.Authentication;

/// <summary>
/// Server-side attendance authentication gate.
/// The method is always resolved from the employee's assigned center; the client cannot choose it.
/// GPS_ONLY validates GPS only and refuses QR authentication, GPS_AND_QR validates both factors and
/// accepts neither one on its own.
/// </summary>
public sealed class AttendanceAuthenticationService : IAttendanceAuthenticationService
{
    private readonly IOrganizationLookupService _organizationLookupService;
    private readonly IWorkLocationLookupService _workLocationLookupService;
    private readonly GpsReadingValidator _gpsReadingValidator;

    public AttendanceAuthenticationService(
        IOrganizationLookupService organizationLookupService,
        IWorkLocationLookupService workLocationLookupService,
        GpsReadingValidator gpsReadingValidator)
    {
        _organizationLookupService = organizationLookupService ?? throw new ArgumentNullException(nameof(organizationLookupService));
        _workLocationLookupService = workLocationLookupService ?? throw new ArgumentNullException(nameof(workLocationLookupService));
        _gpsReadingValidator = gpsReadingValidator ?? throw new ArgumentNullException(nameof(gpsReadingValidator));
    }

    public Task<WorkLocationDetailsDto?> GetWorkLocationAsync(
        Guid workLocationId,
        CancellationToken cancellationToken = default)
    {
        if (workLocationId == Guid.Empty)
        {
            return Task.FromResult<WorkLocationDetailsDto?>(null);
        }

        return _workLocationLookupService.GetWorkLocationByIdAsync(workLocationId, cancellationToken);
    }

    public async Task<AttendanceAuthenticationResult> AuthenticateAsync(
        AttendanceAuthenticationInput input,
        CancellationToken cancellationToken = default)
    {
        if (input == null)
        {
            throw new ArgumentNullException(nameof(input));
        }

        if (input.OrganizationId == Guid.Empty)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.EmployeeNotAuthorized,
                "مرکز سازمانی کارمند مشخص نیست.",
                403);
        }

        // The lookup is fail-closed: unknown or corrupted configurations resolve to GPS_AND_QR.
        var method = await _organizationLookupService.GetAttendanceMethodAsync(input.OrganizationId, cancellationToken);
        bool qrRequired = method == AttendanceMethod.GpsAndQr;
        bool qrProvided = !string.IsNullOrWhiteSpace(input.QrCodeToken);

        if (!qrRequired && qrProvided)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.QrCodeNotAllowed,
                "ثبت تردد با QR Code در این مرکز مجاز نیست.",
                400);
        }

        if (qrRequired && !qrProvided)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.QrCodeRequired,
                "برای ثبت تردد در این مرکز، اسکن کد کیوآر محل کار الزامی است.",
                400);
        }

        WorkLocationDetailsDto? workLocation;
        Guid? qrCodeId = null;

        if (qrRequired)
        {
            // QR authenticity, enabled state, mode, expiration and center ownership.
            var qrValidation = await _workLocationLookupService.ValidateQrCodeAsync(
                input.QrCodeToken ?? string.Empty,
                input.OrganizationId,
                input.NowUtc,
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

            // A valid result without a location id resolves to no location below, which fails the same way.
            workLocation = await _workLocationLookupService.GetWorkLocationByIdAsync(
                qrValidation.WorkLocationId ?? Guid.Empty,
                cancellationToken);

            qrCodeId = qrValidation.QRCodeId;
        }
        else
        {
            workLocation = input.WorkLocationId.HasValue
                ? await _workLocationLookupService.GetWorkLocationByIdAsync(input.WorkLocationId.Value, cancellationToken)
                : await _workLocationLookupService.GetWorkLocationForOrganizationAsync(input.OrganizationId, cancellationToken);
        }

        if (workLocation == null)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.WorkLocationNotFound,
                "محل کار مرتبط با این مرکز یافت نشد.",
                404);
        }

        if (!workLocation.IsActive)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.WorkLocationInactive,
                "محل کار مورد نظر غیرفعال است.",
                400,
                AttendanceScanDataFactory.BuildLocationData(
                    workLocation.Id,
                    workLocation.Name,
                    workLocation.AllowedRadiusInMeters));
        }

        // The employee must use a work location of their own center, which also blocks another
        // center's configuration from being used.
        if (workLocation.OrganizationId != input.OrganizationId)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.EmployeeNotAuthorized,
                "شما مجاز به ثبت تردد در این محل کار نیستید.",
                403);
        }

        var gpsValidation = _gpsReadingValidator.Validate(
            new GpsReadingInput(
                input.Latitude,
                input.Longitude,
                input.GpsAccuracyInMeters,
                input.LocationTimestampUtc),
            workLocation,
            input.NowUtc,
            input.RequireLocationTimestamp);

        return new AttendanceAuthenticationResult(
            method,
            workLocation,
            gpsValidation.Reading,
            gpsValidation.Geofence,
            gpsValidation.DistanceInMeters,
            qrCodeId);
    }
}
