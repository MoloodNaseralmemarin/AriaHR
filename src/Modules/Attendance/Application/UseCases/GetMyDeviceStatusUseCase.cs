using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Shared.Services;

namespace AriaHR.Modules.Attendance.Application.UseCases;

public class GetMyDeviceStatusUseCase : IGetMyDeviceStatusUseCase
{
    private readonly ICurrentUserService _currentUserService;
    private readonly IEmployeeLookupService _employeeLookupService;
    private readonly ITrustedDeviceStatusService? _statusService;

    public GetMyDeviceStatusUseCase(
        ICurrentUserService currentUserService,
        IEmployeeLookupService employeeLookupService,
        ITrustedDeviceStatusService? statusService = null)
    {
        _currentUserService = currentUserService ?? throw new ArgumentNullException(nameof(currentUserService));
        _employeeLookupService = employeeLookupService ?? throw new ArgumentNullException(nameof(employeeLookupService));
        _statusService = statusService;
    }

    public async Task<DeviceStatusDto> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var userId = _currentUserService.UserId;
        if (userId == Guid.Empty)
        {
            throw new UnauthorizedAccessException("کاربر احراز هویت نشده است.");
        }

        var details = await _employeeLookupService.GetEmployeeDetailsByUserIdAsync(userId, cancellationToken);
        if (!details.HasValue)
        {
            throw new UnauthorizedAccessException("اطلاعات کارمندی برای کاربر جاری یافت نشد.");
        }

        var (employeeId, organizationId) = details.Value;

        if (_statusService == null)
        {
            return new DeviceStatusDto
            {
                ApprovalStatus = "Unknown",
                StatusMessage = "سرویس وضعیت دستگاه در دسترس نیست."
            };
        }

        var status = await _statusService.GetStatusAsync(userId, employeeId, organizationId, cancellationToken);

        return new DeviceStatusDto
        {
            DeviceId = status.DeviceId,
            DeviceName = status.DeviceName,
            DeviceType = status.DeviceType,
            IsCurrentDeviceTrusted = status.IsCurrentDeviceTrusted,
            ApprovalStatus = status.ApprovalStatus,
            IsAttendanceAllowed = status.IsAttendanceAllowed,
            RegistrationDate = status.RegistrationDateUtc,
            ApprovalDate = status.ApprovalDateUtc,
            PendingRequestStatus = status.PendingRequestStatus,
            RejectionReason = status.RejectionReason,
            StatusMessage = status.StatusMessage
        };
    }
}