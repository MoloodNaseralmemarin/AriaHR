using AriaHR.Modules.Attendance.Application;
using AriaHR.Modules.Attendance.Application.Authentication;
using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.Exceptions;
using AriaHR.Modules.Attendance.Application.Repositories;
using AriaHR.Shared.Services;
using AriaHR.Modules.Attendance.Application.Services;

namespace AriaHR.Modules.Attendance.Application.UseCases;

/// <summary>
/// Check-out. Authentication is delegated to <see cref="IAttendanceAuthenticationService"/>, so check-out can
/// never be used to bypass the GPS or QR rules that apply to check-in. The verification location is the work
/// location stored on the open attendance record, so an open record always keeps the requirements of the site
/// where it was created. Check-out must come from the same device that registered the open session.
/// </summary>
public class CheckOutUseCase : ICheckOutUseCase
{
    private readonly IAttendanceRecordRepository _repository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IEmployeeLookupService _employeeLookupService;
    private readonly IAttendanceAuthenticationService _authenticationService;
    private readonly ITrustedDeviceLookupService? _trustedDeviceLookupService;
    private readonly ILeaveLookupService? _leaveLookupService;
    private readonly IAttendanceTransactionCoordinator? _transactionCoordinator;
    private readonly IAttendanceReminderCancellationService? _reminderCancellationService;

    public CheckOutUseCase(
        IAttendanceRecordRepository repository,
        ICurrentUserService currentUserService,
        IEmployeeLookupService employeeLookupService,
        IAttendanceAuthenticationService authenticationService,
        ILeaveLookupService? leaveLookupService = null,
        ITrustedDeviceLookupService? trustedDeviceLookupService = null,
        IAttendanceTransactionCoordinator? transactionCoordinator = null,
        IAttendanceReminderCancellationService? reminderCancellationService = null)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _currentUserService = currentUserService ?? throw new ArgumentNullException(nameof(currentUserService));
        _employeeLookupService = employeeLookupService ?? throw new ArgumentNullException(nameof(employeeLookupService));
        _authenticationService = authenticationService ?? throw new ArgumentNullException(nameof(authenticationService));
        _leaveLookupService = leaveLookupService;
        _trustedDeviceLookupService = trustedDeviceLookupService;
        _transactionCoordinator = transactionCoordinator;
        _reminderCancellationService = reminderCancellationService;
    }

    public async Task<AttendanceRecordDto> ExecuteAsync(CheckOutRequest request, CancellationToken cancellationToken = default)
    {
        if (request == null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        var userId = _currentUserService.UserId;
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

        var nowUtc = DateTime.UtcNow;

        if (_leaveLookupService != null && await _leaveLookupService.IsEmployeeOnApprovedLeaveAsync(employeeId, nowUtc, cancellationToken))
        {
            throw new LeaveRestrictionException();
        }

        var activeRecord = await _repository.GetActiveCheckInByEmployeeIdAsync(employeeId, cancellationToken);
        if (activeRecord == null)
        {
            throw new InvalidOperationException("تردد ورودی فعال برای خروج یافت نشد.");
        }

        Guid? verifiedDeviceId = null;
        PendingDeviceBinding? pendingBinding = null;

        if (_trustedDeviceLookupService != null)
        {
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
                TrustedDeviceActions.CheckOut,
                activeRecord.TrustedDeviceId,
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
                if (activeRecord.TrustedDeviceId.HasValue)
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

            if (activeRecord.TrustedDeviceId.HasValue &&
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

        // Identical authentication requirements as check-in, bound to the work location of the open record.
        var authentication = await _authenticationService.AuthenticateAsync(
            organizationId,
            ResolveVerificationWorkLocation(request.WorkLocationId, activeRecord.WorkLocationId),
            new AttendanceGpsInput(request.Latitude, request.Longitude, request.Accuracy, request.LocationTimestampUtc),
            request.QRCodeToken,
            nowUtc,
            requireClientTimestamp: false,
            cancellationToken);

        IAttendanceTransactionScope? transaction = null;
        if (_transactionCoordinator != null)
        {
            transaction = await _transactionCoordinator.BeginAsync(cancellationToken);
        }

        try
        {
            if (pendingBinding != null && _trustedDeviceLookupService != null)
            {
                var bindResult = await _trustedDeviceLookupService.BindAttendanceDeviceAsync(
                    userId,
                    employeeId,
                    organizationId,
                    pendingBinding,
                    cancellationToken);

                if (!bindResult.IsValid)
                {
                    throw new AttendanceScanException(
                        bindResult.ErrorCode ?? AttendanceErrorCodes.DeviceNotTrusted,
                        bindResult.ErrorMessage ?? "ثبت دستگاه ممکن نشد.",
                        bindResult.StatusCode);
                }

                verifiedDeviceId = bindResult.TrustedDeviceId;
            }

            activeRecord.TrustedDeviceId ??= verifiedDeviceId;

            activeRecord.CheckOutTime = nowUtc;
            activeRecord.CheckOutLatitude = request.Latitude;
            activeRecord.CheckOutLongitude = request.Longitude;
            activeRecord.CheckOutAccuracy = authentication.GpsAccuracyInMeters;
            activeRecord.CheckOutDistanceInMeters = authentication.DistanceInMeters;
            activeRecord.CheckOutLocationTimestampUtc = authentication.LocationTimestampUtc;
            activeRecord.WorkLocationId ??= authentication.WorkLocationId;

            if (authentication.QrCodeId.HasValue)
            {
                activeRecord.QRCodeId ??= authentication.QrCodeId;
            }

            if (!string.IsNullOrWhiteSpace(request.DeviceInfo))
            {
                activeRecord.DeviceInfo = string.IsNullOrWhiteSpace(activeRecord.DeviceInfo)
                    ? request.DeviceInfo
                    : $"{activeRecord.DeviceInfo} | Checkout: {request.DeviceInfo}";
            }

            if (!string.IsNullOrWhiteSpace(request.Notes))
            {
                activeRecord.Notes = string.IsNullOrWhiteSpace(activeRecord.Notes)
                    ? request.Notes
                    : $"{activeRecord.Notes}\nCheckout Note: {request.Notes}";
            }

            if (activeRecord.Status != "Approved")
            {
                activeRecord.Status = "Completed";
            }

            await _repository.UpdateAsync(activeRecord, cancellationToken);
            await _repository.SaveChangesAsync(cancellationToken);

            if (_reminderCancellationService != null)
            {
                await _reminderCancellationService.CancelPendingCheckOutRemindersAsync(
                    organizationId,
                    employeeId,
                    nowUtc,
                    cancellationToken);
            }

            if (transaction != null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            var names = await _employeeLookupService.GetEmployeeNamesByIdsAsync(new[] { employeeId }, cancellationToken);
            string? fullName = names.TryGetValue(employeeId, out var nameTuple) ? nameTuple.FullName : null;

            return CheckInUseCase.MapToDto(activeRecord, fullName);
        }
        finally
        {
            if (transaction != null)
            {
                await transaction.DisposeAsync();
            }
        }
    }

    /// <summary>
    /// The open record's work location always wins. A request that names a different location is rejected instead
    /// of silently switching sites, because the other location could have weaker verification requirements.
    /// </summary>
    private static Guid? ResolveVerificationWorkLocation(Guid? requestedWorkLocationId, Guid? boundWorkLocationId)
    {
        Guid? requested = requestedWorkLocationId.HasValue && requestedWorkLocationId.Value != Guid.Empty
            ? requestedWorkLocationId.Value
            : null;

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
}
