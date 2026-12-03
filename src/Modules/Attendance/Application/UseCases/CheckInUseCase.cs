using AriaHR.Modules.Attendance.Application.Authentication;
using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.Exceptions;
using AriaHR.Modules.Attendance.Application.Repositories;
using AriaHR.Modules.Attendance.Domain.Entities;
using AriaHR.Shared.Enums;
using AriaHR.Shared.Services;

namespace AriaHR.Modules.Attendance.Application.UseCases;

public class CheckInUseCase : ICheckInUseCase
{
    private readonly IAttendanceRecordRepository _repository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IEmployeeLookupService _employeeLookupService;
    private readonly IAttendanceAuthenticationService _authenticationService;
    private readonly ILeaveLookupService? _leaveLookupService;

    public CheckInUseCase(
        IAttendanceRecordRepository repository,
        ICurrentUserService currentUserService,
        IEmployeeLookupService employeeLookupService,
        IAttendanceAuthenticationService authenticationService,
        ILeaveLookupService? leaveLookupService = null)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _currentUserService = currentUserService ?? throw new ArgumentNullException(nameof(currentUserService));
        _employeeLookupService = employeeLookupService ?? throw new ArgumentNullException(nameof(employeeLookupService));
        _authenticationService = authenticationService ?? throw new ArgumentNullException(nameof(authenticationService));
        _leaveLookupService = leaveLookupService;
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
            throw new InvalidOperationException("اطلاعات کارمندی برای کاربر جاری یافت نشد.");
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

        // The center's attendance method is read from the database by the authentication service and
        // always overrides whatever method the client claims to use. A QR code is authenticated only
        // when a token is actually supplied; the client's "Method" claim is ignored.
        var authentication = await _authenticationService.AuthenticateAsync(
            new AttendanceAuthenticationInput(
                organizationId,
                (decimal?)request.Latitude,
                (decimal?)request.Longitude,
                request.Accuracy,
                request.LocationTimestampUtc,
                request.WorkLocationId,
                request.QRCodeToken,
                nowUtc,
                RequireLocationTimestamp: false),
            cancellationToken);

        var record = new AttendanceRecord
        {
            Id = Guid.NewGuid(),
            OrganizationId = organizationId,
            EmployeeId = employeeId,
            CheckInTime = nowUtc,
            CheckInLatitude = authentication.Gps.Latitude,
            CheckInLongitude = authentication.Gps.Longitude,
            CheckInAccuracy = authentication.Gps.AccuracyInMeters,
            CheckInDistanceInMeters = authentication.DistanceInMeters,
            CheckInLocationTimestampUtc = authentication.Gps.LocationTimestampUtc,
            WorkLocationId = authentication.WorkLocation.Id,
            QRCodeId = authentication.QrCodeId,
            Method = authentication.Method == AttendanceMethod.GpsOnly ? "GPS" : "QRCode",
            Status = "Present",
            IsWithinGeofence = true,
            DeviceInfo = request.DeviceInfo,
            IPAddress = request.IPAddress,
            Notes = request.Notes,
            CreatedAtUtc = DateTime.UtcNow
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
            CreatedAtUtc = r.CreatedAtUtc
        };
    }
}
