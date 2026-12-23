using AriaHR.Modules.Attendance.Application;
using AriaHR.Modules.Attendance.Application.Authentication;
using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.Exceptions;
using AriaHR.Modules.Attendance.Application.Repositories;
using AriaHR.Modules.Attendance.Application.Services;
using AriaHR.Modules.Attendance.Domain.Entities;
using AriaHR.Shared.Services;

namespace AriaHR.Modules.Attendance.Application.UseCases;

/// <summary>
/// Check-in. Authentication is delegated to <see cref="IAttendanceAuthenticationService"/>, so this endpoint
/// applies exactly the same rules as <see cref="ScanAttendanceUseCase"/>: the verification mode of the work
/// location the employee selected decides whether a QR code is required, and GPS is always validated server-side.
/// The request must come from the employee's registered device; the first successful check-in creates the binding.
/// </summary>
public class CheckInUseCase : ICheckInUseCase
{
    private readonly IAttendanceRecordRepository _repository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IEmployeeLookupService _employeeLookupService;
    private readonly IAttendanceAuthenticationService _authenticationService;
    private readonly ITrustedDeviceLookupService? _trustedDeviceLookupService;
    private readonly ILeaveLookupService? _leaveLookupService;
    private readonly IAttendanceTransactionCoordinator? _transactionCoordinator;
    private readonly IAttendanceReminderCancellationService? _reminderCancellationService;

    public CheckInUseCase(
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

    public async Task<AttendanceRecordDto> ExecuteAsync(CheckInRequest request, CancellationToken cancellationToken = default)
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

        Guid? verifiedDeviceId = null;
        PendingDeviceBinding? pendingBinding = null;

        if (_trustedDeviceLookupService != null)
        {
            if (!IsDeviceRequestComplete(request.DeviceIdentifier, request.ChallengeId, request.Signature))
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
                TrustedDeviceActions.CheckIn,
                openAttendanceTrustedDeviceId: null,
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
                pendingBinding = deviceResult.PendingBinding;
            }
            else
            {
                verifiedDeviceId = deviceResult.TrustedDeviceId;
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

        if (_leaveLookupService != null && await _leaveLookupService.IsEmployeeOnApprovedLeaveAsync(employeeId, nowUtc, cancellationToken))
        {
            throw new LeaveRestrictionException();
        }

        var activeCheckIn = await _repository.GetActiveCheckInByEmployeeIdAsync(employeeId, cancellationToken);
        if (activeCheckIn != null)
        {
            throw new InvalidOperationException("کاربر دارای یک ورود فعال است و باید ابتدا خروج ثبت کند.");
        }

        var authentication = await _authenticationService.AuthenticateAsync(
            organizationId,
            request.WorkLocationId,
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

            var record = new AttendanceRecord
            {
                Id = Guid.NewGuid(),
                OrganizationId = organizationId,
                EmployeeId = employeeId,
                CheckInTime = nowUtc,
                CheckInLatitude = request.Latitude,
                CheckInLongitude = request.Longitude,
                CheckInAccuracy = authentication.GpsAccuracyInMeters,
                CheckInDistanceInMeters = authentication.DistanceInMeters,
                CheckInLocationTimestampUtc = authentication.LocationTimestampUtc,
                WorkLocationId = authentication.WorkLocationId,
                QRCodeId = authentication.QrCodeId,
                Method = authentication.AttendanceRecordMethod,
                Status = "Present",
                IsWithinGeofence = authentication.IsWithinGeofence,
                DeviceInfo = request.DeviceInfo,
                IPAddress = request.IPAddress,
                Notes = request.Notes,
                TrustedDeviceId = verifiedDeviceId,
                CreatedAtUtc = DateTime.UtcNow
            };

            await _repository.AddAsync(record, cancellationToken);
            await _repository.SaveChangesAsync(cancellationToken);

            if (_reminderCancellationService != null)
            {
                await _reminderCancellationService.CancelPendingCheckInRemindersAsync(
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

            return MapToDto(record, fullName);
        }
        finally
        {
            if (transaction != null)
            {
                await transaction.DisposeAsync();
            }
        }
    }

    internal static bool IsDeviceRequestComplete(string? deviceIdentifier, Guid? challengeId, string? signature)
    {
        return !string.IsNullOrWhiteSpace(deviceIdentifier) &&
               challengeId.HasValue &&
               challengeId.Value != Guid.Empty &&
               !string.IsNullOrWhiteSpace(signature);
    }

    internal static AttendanceRecordDto MapToDto(AttendanceRecord r, string? employeeFullName = null)
    {
        return new AttendanceRecordDto
        {
            Id = r.Id,
            OrganizationId = r.OrganizationId,
            EmployeeId = r.EmployeeId,
            EmployeeFullName = employeeFullName,
            CheckInTime = r.CheckInTime,
            CheckOutTime = r.CheckOutTime,
            CheckInLatitude = r.CheckInLatitude,
            CheckInLongitude = r.CheckInLongitude,
            CheckOutLatitude = r.CheckOutLatitude,
            CheckOutLongitude = r.CheckOutLongitude,
            CheckInAccuracy = r.CheckInAccuracy,
            CheckOutAccuracy = r.CheckOutAccuracy,
            CheckInDistanceInMeters = r.CheckInDistanceInMeters,
            CheckOutDistanceInMeters = r.CheckOutDistanceInMeters,
            CheckInLocationTimestampUtc = r.CheckInLocationTimestampUtc,
            CheckOutLocationTimestampUtc = r.CheckOutLocationTimestampUtc,
            WorkLocationId = r.WorkLocationId,
            QRCodeId = r.QRCodeId,
            Method = r.Method,
            Status = r.Status,
            IsWithinGeofence = r.IsWithinGeofence,
            DeviceInfo = r.DeviceInfo,
            IPAddress = r.IPAddress,
            Notes = r.Notes,
            ApprovedBy = r.ApprovedBy,
            ApprovedAt = r.ApprovedAt,
            EffectiveCheckInTimeUtc = r.EffectiveCheckInTimeUtc,
            EffectiveCheckOutTimeUtc = r.EffectiveCheckOutTimeUtc,
            DurationSeconds = AttendanceDurationCalculator.Calculate(r)?.TotalSeconds,
            CreatedAtUtc = r.CreatedAtUtc
        };
    }
}

internal static class TrustedDeviceActions
{
    public const string CheckIn = "CheckIn";
    public const string CheckOut = "CheckOut";
}
