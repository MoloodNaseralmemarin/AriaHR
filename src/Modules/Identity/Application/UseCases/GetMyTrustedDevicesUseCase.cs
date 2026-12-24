using AriaHR.Modules.Identity.Application.DTOs;
using AriaHR.Modules.Identity.Application.Repositories;
using AriaHR.Modules.Identity.Domain.Entities;
using AriaHR.Shared.Services;

namespace AriaHR.Modules.Identity.Application.UseCases;

public class GetMyTrustedDevicesUseCase : IGetMyTrustedDevicesUseCase
{
    private readonly ICurrentUserService _currentUserService;
    private readonly IEmployeeLookupService _employeeLookupService;
    private readonly ITrustedDeviceRepository _deviceRepository;

    public GetMyTrustedDevicesUseCase(
        ICurrentUserService currentUserService,
        IEmployeeLookupService employeeLookupService,
        ITrustedDeviceRepository deviceRepository)
    {
        _currentUserService = currentUserService ?? throw new ArgumentNullException(nameof(currentUserService));
        _employeeLookupService = employeeLookupService ?? throw new ArgumentNullException(nameof(employeeLookupService));
        _deviceRepository = deviceRepository ?? throw new ArgumentNullException(nameof(deviceRepository));
    }

    public async Task<MyTrustedDevicesResponse> ExecuteAsync(CancellationToken cancellationToken = default)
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

        var devices = await _deviceRepository.GetByEmployeeAsync(organizationId, employeeId, cancellationToken);
        var activeDevice = await _deviceRepository.GetActiveByEmployeeAsync(organizationId, employeeId, cancellationToken);
        var currentDeviceId = activeDevice?.Id;

        var mapped = devices.Select(d => Map(d, d.Id == currentDeviceId)).ToList();

        var current = mapped.FirstOrDefault(d => d.IsCurrentDevice);
        var otherActive = mapped.Where(d => d.IsActive && !d.IsCurrentDevice).ToList();
        var pending = mapped.Where(d => string.Equals(d.ApprovalStatus, "Pending", StringComparison.OrdinalIgnoreCase)).ToList();
        var revoked = mapped.Where(d =>
            string.Equals(d.ApprovalStatus, "Revoked", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(d.ApprovalStatus, "Replaced", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(d.ApprovalStatus, "Deactivated", StringComparison.OrdinalIgnoreCase)).ToList();

        return new MyTrustedDevicesResponse
        {
            Devices = mapped,
            CurrentDevice = current,
            OtherActiveDevices = otherActive,
            PendingDevices = pending,
            RevokedDevices = revoked
        };
    }

    private static TrustedDeviceDto Map(AriaHR.Modules.Identity.Domain.Entities.TrustedDevice device, bool isCurrent)
    {
        string approvalStatus = device.Status switch
        {
            "Active" => "Approved",
            "Pending" => "Pending",
            "Revoked" => "Revoked",
            "Replaced" => "Replaced",
            "Deactivated" => "Deactivated",
            _ => "Unknown"
        };

        string activationStatus = device.Status == "Active" ? "Active" : "Inactive";

        return new TrustedDeviceDto
        {
            DeviceId = device.Id,
            DeviceType = MapDeviceType(device.Platform),
            DeviceName = device.DeviceName,
            OperatingSystem = device.Platform,
            OperatingSystemVersion = device.OsVersion,
            Browser = null,
            BrowserVersion = null,
            RegistrationDate = device.CreatedAtUtc,
            LastActivityDate = device.LastSeenAtUtc,
            ApprovalStatus = approvalStatus,
            ActivationStatus = activationStatus,
            IsCurrentDevice = isCurrent,
            RevocationDate = device.RevokedAtUtc,
            AppVersion = device.AppVersion
        };
    }

    private static string MapDeviceType(string platform)
    {
        if (string.IsNullOrWhiteSpace(platform))
        {
            return "Unknown";
        }

        var value = platform.Trim().ToLowerInvariant();

        if (value.Contains("tablet") || value.Contains("ipad"))
        {
            return "Tablet";
        }

        if (value.Contains("android") || value.Contains("ios") || value.Contains("iphone"))
        {
            return "Mobile";
        }

        if (value.Contains("windows") || value.Contains("mac") || value.Contains("linux"))
        {
            return "Desktop";
        }

        return "Unknown";
    }
}
