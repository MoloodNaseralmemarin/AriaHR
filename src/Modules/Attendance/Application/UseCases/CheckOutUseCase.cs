using AriaHR.Modules.Attendance.Application;
using AriaHR.Modules.Attendance.Application.Authentication;
using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.Exceptions;
using AriaHR.Modules.Attendance.Application.Repositories;
using AriaHR.Modules.Attendance.Domain.Entities;
using AriaHR.Shared.Services;

namespace AriaHR.Modules.Attendance.Application.UseCases;

/// <summary>
/// Check-out. Authentication is delegated to <see cref=\"IAttendanceAuthenticationService\"/>, so check-out can
/// never be used to bypass the GPS or QR rules that apply to check-in. The verification location is the work
/// location stored on the open attendance record, so an open record always keeps the requirements of the site
/// where it was created.
/// Now also enforces that check-out must use the same device as check-in.
/// </summary>
public class CheckOutUseCase : ICheckOutUseCase
{
    private readonly IAttendanceRecordRepository _repository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IEmployeeLookupService _employeeLookupService;
    private readonly IAttendanceAuthenticationService _authenticationService;
    private readonly ILeaveLookupService? _leaveLookupService;
    private readonly ITrustedDeviceService? _trustedDeviceService;

    public CheckOutUseCase(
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

        // Check device binding: check-out must use the same device as check-in
        if (_trustedDeviceService != null)
        {
            var checkInDevice = await _trustedDeviceService.GetActiveDeviceAsync(employeeId, cancellationToken);

            if (checkInDevice != null)
            {
                bool deviceMatches = await _trustedDeviceService.ValidateDeviceAsync(
                    employeeId,
                    request.DeviceId ?? string.Empty,
                    cancellationToken);

                if (!deviceMatches)
                {
                    // Reject check-out from a different device
                    throw new AttendanceScanException(
                        AttendanceErrorCodes.DeviceMismatch,
                        "برای ثبت خروج، باید از همان دستگاهی استفاده کنید که ورود خود را با آن ثبت کرده‌اید.",
                        400);
                }
            }
        }

        // Step 1: Perform attendance authentication (GPS + QR validation)
        // Use the work location from the open record for validation
        var verificationWorkLocation = activeRecord.WorkLocationId ?? request.WorkLocationId;

        var authentication = await _authenticationService.AuthenticateAsync(
            organizationId,
            ResolveVerificationWorkLocation(request.WorkLocationId, activeRecord.WorkLocationId),
            new AttendanceGpsInput(request.Latitude, request.Longitude, request.Accuracy, request.LocationTimestampUtc),
            request.QRCodeToken,
            nowUtc,
            requireClientTimestamp: false,
            cancellationToken);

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
                : activeRecord.DeviceInfo + " | Checkout: " + request.DeviceInfo;
        }

        if (!string.IsNullOrWhiteSpace(request.Notes))
        {
            activeRecord.Notes = string.IsNullOrWhiteSpace(activeRecord.Notes)
                ? request.Notes
                : activeRecord.Notes + "\nCheckout Note: " + request.Notes;
        }

        if (activeRecord.Status != "Approved")
        {
            activeRecord.Status = "Completed";
        }

        // Update the trusted device ID on the record
        if (_trustedDeviceService != null)
        {
            var checkInDevice = await _trustedDeviceService.GetActiveDeviceAsync(employeeId, cancellationToken);
            activeRecord.TrustedDeviceId = checkInDevice?.Id;
        }

        await _repository.UpdateAsync(activeRecord, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);

        var names = await _employeeLookupService.GetEmployeeNamesByIdsAsync(new[] { employeeId }, cancellationToken);
        string? fullName = names.TryGetValue(employeeId, out var nameTuple) ? nameTuple.FullName : null;

        return CheckInUseCase.MapToDto(activeRecord, fullName);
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
                "ثبتCheckout باید در همان محل کاری انجام شود که ورود در آن ثبت شده است.",
                400);
        }

        return boundWorkLocationId;
    }
}