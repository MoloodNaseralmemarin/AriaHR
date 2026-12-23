using AriaHR.Modules.Attendance.Application.Authentication;
using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.Exceptions;
using AriaHR.Modules.Attendance.Application.Geofencing;
using AriaHR.Modules.Attendance.Application.Options;
using AriaHR.Modules.Attendance.Application.Repositories;
using AriaHR.Modules.Attendance.Application.Shifts;
using AriaHR.Modules.Attendance.Domain.Entities;
using AriaHR.Shared.Services;
using AriaHR.Shared.Utils;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AriaHR.Modules.Attendance.Application.UseCases;

/// <summary>
/// GPS attendance registration, optionally combined with a QR scan depending on the work location the employee
/// selected. The employee identity comes from JWT claims; the verification mode, coordinates, allowed radius and
/// shift rules are always read from the selected work location in the database and every validation decision is
/// made on the server. There is no center-level fallback and no automatic nearest-location selection.
/// </summary>
public class ScanAttendanceUseCase : IScanAttendanceUseCase
{
    private const string CheckInAction = "CheckIn";
    private const string CheckOutAction = "CheckOut";

    private readonly IAttendanceRecordRepository _repository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IEmployeeLookupService _employeeLookupService;
    private readonly IWorkLocationLookupService _workLocationLookupService;
    private readonly IAttendanceAuthenticationService _authenticationService;
    private readonly ITrustedDeviceLookupService? _trustedDeviceLookupService;
    private readonly AttendancePolicyOptions _policyOptions;
    private readonly IShiftLookupService? _shiftLookupService;
    private readonly ILeaveLookupService? _leaveLookupService;
    private readonly ILogger<ScanAttendanceUseCase>? _logger;
    private readonly IAttendanceTransactionCoordinator? _transactionCoordinator;

    public ScanAttendanceUseCase(
        IAttendanceRecordRepository repository,
        ICurrentUserService currentUserService,
        IEmployeeLookupService employeeLookupService,
        IWorkLocationLookupService workLocationLookupService,
        IAttendanceAuthenticationService authenticationService,
        IOptions<AttendancePolicyOptions> policyOptions,
        IShiftLookupService? shiftLookupService = null,
        ILeaveLookupService? leaveLookupService = null,
        ILogger<ScanAttendanceUseCase>? logger = null,
        ITrustedDeviceLookupService? trustedDeviceLookupService = null,
        IAttendanceTransactionCoordinator? transactionCoordinator = null)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _currentUserService = currentUserService ?? throw new ArgumentNullException(nameof(currentUserService));
        _employeeLookupService = employeeLookupService ?? throw new ArgumentNullException(nameof(employeeLookupService));
        _workLocationLookupService = workLocationLookupService ?? throw new ArgumentNullException(nameof(workLocationLookupService));
        _authenticationService = authenticationService ?? throw new ArgumentNullException(nameof(authenticationService));
        _policyOptions = policyOptions?.Value ?? new AttendancePolicyOptions();
        _trustedDeviceLookupService = trustedDeviceLookupService;
        _transactionCoordinator = transactionCoordinator;
        _shiftLookupService = shiftLookupService;
        _leaveLookupService = leaveLookupService;
        _logger = logger;
    }

    public async Task<AttendanceScanResponse> ExecuteAsync(
        ScanAttendanceRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request == null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        Guid userId = _currentUserService.UserId;
        if (userId == Guid.Empty)
        {
            throw new UnauthorizedAccessException("کاربر احراز هویت نشده است.");
        }

        var employeeDetails = await _employeeLookupService.GetEmployeeDetailsByUserIdAsync(userId, cancellationToken);
        if (!employeeDetails.HasValue)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.EmployeeNotFound,
                "اطلاعات کارمندی برای کاربر جاری یافت نشد.",
                403);
        }

        var (employeeId, organizationId) = employeeDetails.Value;

        Guid? verifiedDeviceId = null;
        PendingDeviceBinding? pendingBinding = null;
        AttendanceRecord? activeRecord = null;
        string? deviceAttendanceAction = null;

        if (_trustedDeviceLookupService != null)
        {
            activeRecord = await _repository.GetActiveCheckInByEmployeeIdAsync(employeeId, cancellationToken);
            deviceAttendanceAction = ResolveAction(request.AttendanceAction, activeRecord != null);

            if (!CheckInUseCase.IsDeviceRequestComplete(request.DeviceIdentifier, request.ChallengeId, request.Signature))
            {
                throw new AttendanceScanException(
                    AttendanceErrorCodes.DeviceRequired,
                    AttendanceDeviceMessages.DeviceRequired,
                    400);
            }

            var deviceResult = await _trustedDeviceLookupService.VerifyAttendanceDeviceAsync(
                userId,
                employeeId,
                organizationId,
                request.DeviceIdentifier!,
                request.ChallengeId!.Value,
                request.Signature!,
                deviceAttendanceAction,
                activeRecord?.TrustedDeviceId,
                cancellationToken);

            if (!deviceResult.IsValid)
            {
                throw new AttendanceScanException(
                    deviceResult.ErrorCode ?? AttendanceErrorCodes.DeviceNotTrusted,
                    deviceResult.ErrorMessage ?? "دستگاه معتمد نامعتبر است.",
                    deviceResult.StatusCode);
            }

            if (deviceResult.RequiresBinding)
            {
                if (deviceAttendanceAction == CheckOutAction && activeRecord?.TrustedDeviceId != null)
                {
                    throw new AttendanceScanException(
                        AttendanceErrorCodes.DeviceMismatch,
                        AttendanceDeviceMessages.CheckoutDifferentDevice,
                        403);
                }

                pendingBinding = deviceResult.PendingBinding;
            }
            else
            {
                verifiedDeviceId = deviceResult.TrustedDeviceId;
            }

            if (activeRecord != null &&
                deviceAttendanceAction == CheckOutAction &&
                activeRecord.TrustedDeviceId.HasValue &&
                verifiedDeviceId.HasValue &&
                activeRecord.TrustedDeviceId.Value != verifiedDeviceId.Value)
            {
                throw new AttendanceScanException(
                    AttendanceErrorCodes.DeviceMismatch,
                    AttendanceDeviceMessages.CheckoutDifferentDevice,
                    403);
            }

            if (request.DeviceId.HasValue &&
                verifiedDeviceId.HasValue &&
                request.DeviceId.Value != verifiedDeviceId.Value)
            {
                throw new AttendanceScanException(
                    AttendanceErrorCodes.DeviceNotTrusted,
                    "شناسه دستگاه با دستگاه ثبت‌شده مطابقت ندارد.",
                    403);
            }
        }

        DateTime nowUtc = DateTime.UtcNow;

        string? idempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey)
            ? null
            : request.IdempotencyKey.Trim();

        if (idempotencyKey != null && idempotencyKey.Length > 100)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.InvalidRequest,
                "شناسه یکتای درخواست نمی‌تواند بیش از ۱۰۰ کاراکتر باشد.",
                400);
        }

        if (idempotencyKey != null)
        {
            var replayed = await _repository.GetByEmployeeAndIdempotencyKeyAsync(employeeId, idempotencyKey, cancellationToken);
            if (replayed != null)
            {
                bool isCheckOutReplay = string.Equals(replayed.CheckOutIdempotencyKey, idempotencyKey, StringComparison.Ordinal);
                string originalAction = isCheckOutReplay ? CheckOutAction : CheckInAction;

                // A previously used idempotency key may only replay the exact same request. Reusing it
                // for a different attendance action is a client error, not a replay.
                if (!string.IsNullOrWhiteSpace(request.AttendanceAction) &&
                    !string.Equals(request.AttendanceAction.Trim(), originalAction, StringComparison.OrdinalIgnoreCase))
                {
                    throw new AttendanceScanException(
                        AttendanceErrorCodes.IdempotencyKeyReused,
                        "شناسه یکتای درخواست قبلاً برای عملیات دیگری استفاده شده است.",
                        409);
                }

                return await BuildReplayResponseAsync(replayed, originalAction, cancellationToken);
            }
        }

        if (request.DeviceInfo != null && request.DeviceInfo.Length > 500)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.InvalidRequest,
                "اطلاعات دستگاه نمی‌تواند بیشتر از ۵۰۰ کاراکتر باشد.",
                400);
        }

        if (request.Notes != null && request.Notes.Length > 1000)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.InvalidRequest,
                "توضیحات نمی‌تواند بیشتر از ۱۰۰۰ کاراکتر باشد.",
                400);
        }

        string attendanceAction;
        if (_trustedDeviceLookupService == null)
        {
            activeRecord = await _repository.GetActiveCheckInByEmployeeIdAsync(employeeId, cancellationToken);
            attendanceAction = ResolveAction(request.AttendanceAction, activeRecord != null);
        }
        else
        {
            attendanceAction = deviceAttendanceAction!;
        }

        if (attendanceAction == CheckInAction && activeRecord != null)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.DuplicateAttendance,
                "برای امروز ورود فعال ثبت شده است. ابتدا خروج ثبت کنید.",
                409);
        }

        if (attendanceAction == CheckOutAction && activeRecord == null)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.InvalidAttendanceAction,
                "تردد ورودی فعالی برای ثبت خروج یافت نشد.",
                400);
        }

        Guid? verificationWorkLocationId = ResolveVerificationWorkLocation(
            request.WorkLocationId,
            attendanceAction,
            activeRecord);

        // The selected work location decides the method; GPS, QR and the geofence are all evaluated against it.
        var authentication = await _authenticationService.AuthenticateAsync(
            organizationId,
            verificationWorkLocationId,
            new AttendanceGpsInput(
                request.Latitude.HasValue ? (double)request.Latitude.Value : null,
                request.Longitude.HasValue ? (double)request.Longitude.Value : null,
                request.GpsAccuracyInMeters,
                request.LocationTimestampUtc),
            request.QRCodeToken,
            nowUtc,
            requireClientTimestamp: true,
            cancellationToken);

        // Coordinates are never logged; only the derived geofence facts are.
        _logger?.LogInformation(
            "Attendance geofence evaluated: method={AttendanceMethod} distance={DistanceMeters:F1}m accuracy={AccuracyMeters:F1}m uncertaintyCredit={UncertaintyCreditMeters:F1}m effectiveDistance={EffectiveDistanceMeters:F1}m radius={AllowedRadiusMeters:F1}m outcome={GeofenceOutcome}",
            authentication.AttendanceMethod,
            authentication.Geofence.DistanceInMeters,
            authentication.GpsAccuracyInMeters,
            authentication.Geofence.UncertaintyCreditMeters,
            authentication.Geofence.EffectiveDistanceInMeters,
            authentication.AllowedRadiusInMeters,
            authentication.Geofence.Outcome);

        if (_leaveLookupService != null &&
            await _leaveLookupService.IsEmployeeOnApprovedLeaveAsync(employeeId, nowUtc, cancellationToken))
        {
            throw new LeaveRestrictionException();
        }

        // Shift assignment and working window.
        var shiftEvaluation = await ValidateShiftAsync(employeeId, attendanceAction, nowUtc, cancellationToken);

        // Persist only after every validation passed. Binding and attendance write share one transaction.
        if (attendanceAction == CheckInAction)
        {
            IAttendanceTransactionScope? transaction = _transactionCoordinator != null
                ? await _transactionCoordinator.BeginAsync(cancellationToken)
                : null;

            try
            {
                if (pendingBinding != null && _trustedDeviceLookupService != null)
                {
                    var bindResult = await _trustedDeviceLookupService.BindAttendanceDeviceAsync(
                        userId, employeeId, organizationId, pendingBinding, cancellationToken);

                    if (!bindResult.IsValid)
                    {
                        throw new AttendanceScanException(
                            bindResult.ErrorCode ?? AttendanceErrorCodes.DeviceNotTrusted,
                            bindResult.ErrorMessage ?? "ثبت دستگاه ممکن نشد.",
                            bindResult.StatusCode);
                    }

                    verifiedDeviceId = bindResult.TrustedDeviceId;
                }

                var record = new AttendanceRecord
                {
                    Id = Guid.NewGuid(),
                    OrganizationId = organizationId,
                    EmployeeId = employeeId,
                    CheckInTime = nowUtc,
                    CheckInLatitude = (double)request.Latitude!.Value,
                    CheckInLongitude = (double)request.Longitude!.Value,
                    CheckInAccuracy = authentication.GpsAccuracyInMeters,
                    CheckInDistanceInMeters = authentication.DistanceInMeters,
                    CheckInLocationTimestampUtc = authentication.LocationTimestampUtc,
                    CheckInIdempotencyKey = idempotencyKey,
                    WorkLocationId = authentication.WorkLocationId,
                    QRCodeId = authentication.QrCodeId,
                    Method = authentication.AttendanceRecordMethod,
                    Status = "Present",
                    IsWithinGeofence = true,
                    DeviceInfo = request.DeviceInfo,
                    Notes = request.Notes,
                    TrustedDeviceId = verifiedDeviceId,
                    CreatedAtUtc = nowUtc
                };

                await _repository.AddAsync(record, cancellationToken);
                await _repository.SaveChangesAsync(cancellationToken);

                if (transaction != null)
                {
                    await transaction.CommitAsync(cancellationToken);
                }

                return AttendanceScanResponse.Ok(
                    AttendanceErrorCodes.AttendanceRegistered,
                    "حضور شما با موفقیت ثبت شد",
                    BuildData(record, authentication, CheckInAction, shiftEvaluation.IsLate, shiftEvaluation.IsEarlyDeparture, isReplay: false, shiftName: shiftEvaluation.ShiftName));
            }
            finally
            {
                if (transaction != null)
                {
                    await transaction.DisposeAsync();
                }
            }
        }

        var active = activeRecord!;
        IAttendanceTransactionScope? checkoutTransaction = _transactionCoordinator != null
            ? await _transactionCoordinator.BeginAsync(cancellationToken)
            : null;

        try
        {
            if (pendingBinding != null && _trustedDeviceLookupService != null)
            {
                var bindResult = await _trustedDeviceLookupService.BindAttendanceDeviceAsync(
                    userId, employeeId, organizationId, pendingBinding, cancellationToken);

                if (!bindResult.IsValid)
                {
                    throw new AttendanceScanException(
                        bindResult.ErrorCode ?? AttendanceErrorCodes.DeviceNotTrusted,
                        bindResult.ErrorMessage ?? "ثبت دستگاه ممکن نشد.",
                        bindResult.StatusCode);
                }

                verifiedDeviceId = bindResult.TrustedDeviceId;
            }

            if (active.TrustedDeviceId.HasValue &&
                verifiedDeviceId.HasValue &&
                active.TrustedDeviceId.Value != verifiedDeviceId.Value)
            {
                throw new AttendanceScanException(
                    AttendanceErrorCodes.DeviceMismatch,
                    AttendanceDeviceMessages.CheckoutDifferentDevice,
                    403);
            }

            active.CheckOutTime = nowUtc;
            active.CheckOutLatitude = (double)request.Latitude!.Value;
            active.CheckOutLongitude = (double)request.Longitude!.Value;
            active.CheckOutAccuracy = authentication.GpsAccuracyInMeters;
            active.CheckOutDistanceInMeters = authentication.DistanceInMeters;
            active.CheckOutLocationTimestampUtc = authentication.LocationTimestampUtc;
            active.CheckOutIdempotencyKey = idempotencyKey;
            active.WorkLocationId ??= authentication.WorkLocationId;

            if (authentication.QrCodeId.HasValue)
            {
                active.QRCodeId ??= authentication.QrCodeId;
            }

            if (!string.IsNullOrWhiteSpace(request.DeviceInfo))
            {
                active.DeviceInfo = string.IsNullOrWhiteSpace(active.DeviceInfo)
                    ? request.DeviceInfo
                    : $"{active.DeviceInfo} | Checkout: {request.DeviceInfo}";
            }

            if (!string.IsNullOrWhiteSpace(request.Notes))
            {
                active.Notes = string.IsNullOrWhiteSpace(active.Notes)
                    ? request.Notes
                    : $"{active.Notes}\nCheckout Note: {request.Notes}";
            }

            if (active.Status != "Approved")
            {
                active.Status = "Completed";
            }

            active.TrustedDeviceId ??= verifiedDeviceId;

            active.UpdatedAtUtc = nowUtc;

            await _repository.UpdateAsync(active, cancellationToken);
            await _repository.SaveChangesAsync(cancellationToken);

            if (checkoutTransaction != null)
            {
                await checkoutTransaction.CommitAsync(cancellationToken);
            }

            return AttendanceScanResponse.Ok(
                AttendanceErrorCodes.AttendanceRegistered,
                "خروج شما با موفقیت ثبت شد",
                BuildData(active, authentication, CheckOutAction, isLate: false, isEarlyDeparture: shiftEvaluation.IsEarlyDeparture, isReplay: false, shiftName: shiftEvaluation.ShiftName));
        }
        finally
        {
            if (checkoutTransaction != null)
            {
                await checkoutTransaction.DisposeAsync();
            }
        }
    }

    private async Task<ShiftEvaluation> ValidateShiftAsync(
        Guid employeeId,
        string attendanceAction,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        if (!_policyOptions.ShiftValidationEnabled || _shiftLookupService == null)
        {
            return new ShiftEvaluation(false, false, null);
        }

        var (localDate, localTime) = TimezoneHelper.GetIranLocalComponents(nowUtc);
        var assignment = await _shiftLookupService.GetShiftAssignmentForEmployeeOnDateAsync(
            employeeId,
            localDate,
            cancellationToken);

        if (assignment == null)
        {
            // Employees without an assignment are not blocked; existing attendance behaviour is preserved.
            return new ShiftEvaluation(false, false, null);
        }

        if (!assignment.IsShiftActive)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.ShiftValidationFailed,
                $"شیفت «{assignment.ShiftName}» غیرفعال است.",
                400);
        }

        try
        {
            var evaluation = attendanceAction == CheckInAction
                ? ShiftTimeValidator.ValidateCheckIn(assignment, localTime, _policyOptions)
                : ShiftTimeValidator.ValidateCheckOut(assignment, localTime, _policyOptions);

            return new ShiftEvaluation(evaluation.IsLate, evaluation.IsEarlyDeparture, assignment.ShiftName);
        }
        catch (InvalidOperationException ex)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.ShiftValidationFailed,
                ex.Message,
                400);
        }
    }

    private async Task<AttendanceScanResponse> BuildReplayResponseAsync(
        AttendanceRecord record,
        string action,
        CancellationToken cancellationToken)
    {
        WorkLocationDetailsDto? workLocation = null;
        if (record.WorkLocationId.HasValue)
        {
            workLocation = await _workLocationLookupService.GetWorkLocationByIdAsync(record.WorkLocationId.Value, cancellationToken);
        }

        var data = new AttendanceScanData
        {
            AttendanceId = record.Id,
            WorkLocationId = record.WorkLocationId,
            WorkLocationName = workLocation?.Name,
            AttendanceAction = action,
            DistanceInMeters = action == CheckInAction
                ? ToMeters(record.CheckInDistanceInMeters)
                : ToMeters(record.CheckOutDistanceInMeters),
            AllowedRadiusInMeters = workLocation?.AllowedRadiusInMeters,
            RegisteredAtUtc = action == CheckInAction ? record.CheckInTime : record.CheckOutTime,
            AttendanceStatus = record.Status,
            DurationSeconds = Services.AttendanceDurationCalculator.Calculate(record)?.TotalSeconds,
            IsReplay = true
        };

        return AttendanceScanResponse.Ok(
            AttendanceErrorCodes.AttendanceRegistered,
            "این درخواست قبلاً ثبت شده است و مجدداً ثبت نشد.",
            data);
    }

    private static AttendanceScanData BuildData(
        AttendanceRecord record,
        AttendanceAuthenticationResult authentication,
        string action,
        bool isLate,
        bool isEarlyDeparture,
        bool isReplay,
        string? shiftName)
    {
        return new AttendanceScanData
        {
            AttendanceId = record.Id,
            WorkLocationId = authentication.WorkLocationId,
            WorkLocationName = authentication.WorkLocationName,
            AttendanceAction = action,
            AttendanceMethod = authentication.AttendanceMethod.ToString(),
            QrCodeVerified = authentication.IsQrVerified,
            DistanceInMeters = ToMeters(authentication.DistanceInMeters),
            AllowedRadiusInMeters = authentication.AllowedRadiusInMeters,
            GpsAccuracyInMeters = authentication.GpsAccuracyInMeters,
            EffectiveDistanceMeters = ToMeters(authentication.Geofence.EffectiveDistanceInMeters),
            UncertaintyCreditMeters = authentication.Geofence.UncertaintyCreditMeters,
            GeofenceOutcome = authentication.Geofence.Outcome.ToString(),
            RegisteredAtUtc = action == CheckInAction ? record.CheckInTime : record.CheckOutTime,
            AttendanceStatus = record.Status,
            DurationSeconds = Services.AttendanceDurationCalculator.Calculate(record)?.TotalSeconds,
            IsLate = isLate,
            IsEarlyDeparture = isEarlyDeparture,
            ShiftName = shiftName,
            IsReplay = isReplay
        };
    }

    private static decimal ToMeters(double? value)
    {
        return value.HasValue
            ? Math.Round((decimal)value.Value, 1, MidpointRounding.AwayFromZero)
            : 0m;
    }

    private static decimal ToMeters(double value)
    {
        return Math.Round((decimal)value, 1, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Resolves the work location that authorizes the request. Check-out keeps the location stored on the open
    /// record, so an open record cannot be moved to another location that has weaker verification requirements.
    /// </summary>
    private static Guid? ResolveVerificationWorkLocation(
        Guid? requestedWorkLocationId,
        string attendanceAction,
        AttendanceRecord? activeRecord)
    {
        Guid? requested = requestedWorkLocationId.HasValue && requestedWorkLocationId.Value != Guid.Empty
            ? requestedWorkLocationId.Value
            : null;

        if (attendanceAction != CheckOutAction)
        {
            return requested;
        }

        Guid? boundWorkLocationId = activeRecord?.WorkLocationId;
        if (!boundWorkLocationId.HasValue || boundWorkLocationId.Value == Guid.Empty)
        {
            return requested;
        }

        if (requested.HasValue && requested.Value != boundWorkLocationId.Value)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.WorkLocationMismatch,
                "ثبت خروج باید در همان محل کاری انجام شود که ورود در آن ثبت شده است.",
                400);
        }

        return boundWorkLocationId;
    }

    private static string ResolveAction(string? requestedAction, bool hasActiveCheckIn)
    {
        if (string.IsNullOrWhiteSpace(requestedAction))
        {
            return hasActiveCheckIn ? CheckOutAction : CheckInAction;
        }

        string normalized = requestedAction.Trim();
        if (string.Equals(normalized, CheckInAction, StringComparison.OrdinalIgnoreCase))
        {
            return CheckInAction;
        }

        if (string.Equals(normalized, CheckOutAction, StringComparison.OrdinalIgnoreCase))
        {
            return CheckOutAction;
        }

        throw new AttendanceScanException(
            AttendanceErrorCodes.InvalidAttendanceAction,
            "نوع عملیات تردد باید CheckIn یا CheckOut باشد.",
            400);
    }

    private readonly record struct ShiftEvaluation(bool IsLate, bool IsEarlyDeparture, string? ShiftName);
}
