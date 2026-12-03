using AriaHR.Modules.Attendance.Application.Authentication;
using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.Exceptions;
using AriaHR.Modules.Attendance.Application.Repositories;
using AriaHR.Shared.Services;

namespace AriaHR.Modules.Attendance.Application.UseCases;

public class CheckOutUseCase : ICheckOutUseCase
{
    private readonly IAttendanceRecordRepository _repository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IEmployeeLookupService _employeeLookupService;
    private readonly IAttendanceAuthenticationService _authenticationService;
    private readonly ILeaveLookupService? _leaveLookupService;

    public CheckOutUseCase(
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
            throw new InvalidOperationException("اطلاعات کارمندی برای کاربر جاری یافت نشد.");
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

        // Check-out requires exactly the same authenticated attendance attempt as check-in.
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

        activeRecord.CheckOutTime = nowUtc;
        activeRecord.CheckOutLatitude = authentication.Gps.Latitude;
        activeRecord.CheckOutLongitude = authentication.Gps.Longitude;
        activeRecord.CheckOutAccuracy = authentication.Gps.AccuracyInMeters;
        activeRecord.CheckOutDistanceInMeters = authentication.DistanceInMeters;
        activeRecord.CheckOutLocationTimestampUtc = authentication.Gps.LocationTimestampUtc;
        activeRecord.WorkLocationId ??= authentication.WorkLocation.Id;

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

        var names = await _employeeLookupService.GetEmployeeNamesByIdsAsync(new[] { employeeId }, cancellationToken);
        string? fullName = names.TryGetValue(employeeId, out var nameTuple) ? nameTuple.FullName : null;

        return CheckInUseCase.MapToDto(activeRecord, fullName);
    }
}
