using AriaHR.Modules.Attendance.Application;
using AriaHR.Modules.Attendance.Application.Authentication;
using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.Exceptions;
using AriaHR.Modules.Attendance.Application.Repositories;
using AriaHR.Modules.Attendance.Domain.Entities;
using AriaHR.Shared.Services;

namespace AriaHR.Modules.Attendance.Application.UseCases;

/// <summary>
/// Check-in. Authentication is delegated to <see cref=\"IAttendanceAuthenticationService\"/>, so this endpoint
/// applies exactly the same rules as <see cref=\"ScanAttendanceUseCase\"/>: the verification mode of the work
/// location the employee selected decides whether a QR code is required, and GPS is always validated server-side.
/// Now also handles automatic device binding on first successful check-in.
/// </summary>
public class CheckInUseCase : ICheckInUseCase
{
    private readonly IAttendanceRecordRepository _repository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IEmployeeLookupService _employeeLookupService;
    private readonly IAttendanceAuthenticationService _authenticationService;
    private readonly ILeaveLookupService? _leaveLookupService;
    private readonly ITrustedDeviceService? _trustedDeviceService;

    public CheckInUseCase(
        IAttendanceRecordRepository repository,
        ICurrentUserService currentUserService,
        IEmployeeLookupService employeeLookupService,
        IAttendanceAuthenticationService authenticationService,
        ILeaveLookupService? leaveLookupService = null,
        ITrustedDeviceService? trustedDeviceService = null)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _currentUserService = currentUserService ?? throw new ArgumentNullException(nameof(currentUserService));
        _employeeLookupService = employeeLookupService ?? throw new ArgumentNullException(nameof(employeeLookupService));
        _authenticationService = authenticationService ?? throw new ArgumentNullException(nameof(authenticationService));
        _leaveLookupService = leaveLookupService;
        _trustedDeviceService = trustedDeviceService;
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

        if (_leaveLookupService != null && await _leaveLookupService.IsEmployeeOnApprovedLeaveAsync(employeeId, nowUtc, cancellationToken))
        {
            throw new LeaveRestrictionException();
        }

        var activeCheckIn = await _repository.GetActiveCheckInByEmployeeIdAsync(employeeId, cancellationToken);
        if (activeCheckIn != null)
        {
            throw new InvalidOperationException("کاربر دارای یک ورود فعال است و باید ابتدا خروج ثبت کند.");
        }

        // Step 1: Perform attendance authentication (GPS + QR validation)
        var authentication = await _authenticationService.AuthenticateAsync(
            organizationId,
            request.WorkLocationId,
            new AttendanceGpsInput(request.Latitude, request.Longitude, request.Accuracy, request.LocationTimestampUtc),
            request.QRCodeToken,
            nowUtc,
            requireClientTimestamp: false,
            cancellationToken);

        // Step 2: Check if employee has an active trusted device
        bool hasActiveDevice = false;
        if (_trustedDeviceService != null)
        {
            hasActiveDevice = await _trustedDeviceService.ValidateDeviceAsync(employeeId, request.DeviceId ?? string.Empty, cancellationToken);
        }

        // Step 3: Automatic device registration on first check-in
        // If no active device exists, bind the current device automatically
        if (!hasActiveDevice && !string.IsNullOrWhiteSpace(request.DeviceId) && _trustedDeviceService != null)
        {
            try
            {
                await _trustedDeviceService.RegisterDeviceAsync(employeeId, request.DeviceId, cancellationToken);
                hasActiveDevice = true;
            }
            catch (InvalidOperationException)
            {
                // Race condition: another request just registered a device
                // Re-validate after the race
                hasActiveDevice = await _trustedDeviceService.ValidateDeviceAsync(employeeId, request.DeviceId ?? string.Empty, cancellationToken);
            }
        }

        // Step 4: If device validation failed and employee has an active different device, reject
        if (!hasActiveDevice && _trustedDeviceService != null)
        {
            // Check if employee has any active trusted device
            var activeDevice = await _trustedDeviceService.GetActiveDeviceAsync(employeeId, cancellationToken);
            if (activeDevice != null)
            {
                // Employee has an active device but it doesn't match - reject check-in
                throw new AttendanceScanException(
                    AttendanceErrorCodes.DeviceMismatch,
                    "این حساب کاربری به دستگاه دیگری متصل است. برای ثبت تردد، لطفاً از دستگاه ثبت‌شده خود استفاده کنید.",
                    403);
            }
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
            CreatedAtUtc = DateTime.UtcNow,
            // Store the trusted device ID if we have one
            TrustedDeviceId = hasActiveDevice ? (await _trustedDeviceService?.GetActiveDeviceAsync(employeeId, cancellationToken))?.Id : null,
            DeviceValidated = hasActiveDevice
        };

        await _repository.AddAsync(record, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);

        var names = await _employeeLookupService.GetEmployeeNamesByIdsAsync(new[] { employeeId }, cancellationToken);
        string? fullName = names.TryGetValue(employeeId, out var nameTuple) ? nameTuple.FullName : null;

        return MapToDto(record, fullName);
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
            CreatedAtUtc = r.CreatedAtUtc,
            TrustedDeviceId = r.TrustedDeviceId,
            DeviceValidated = r.DeviceValidated
        };
    }
}