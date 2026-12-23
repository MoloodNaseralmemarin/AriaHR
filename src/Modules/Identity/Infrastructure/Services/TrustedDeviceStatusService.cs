using AriaHR.Modules.Identity.Application.Repositories;
using AriaHR.Modules.Identity.Domain.Entities;
using AriaHR.Shared.Services;

namespace AriaHR.Modules.Identity.Infrastructure.Services;

public sealed class TrustedDeviceStatusService : ITrustedDeviceStatusService
{
    private readonly ITrustedDeviceRepository _deviceRepository;
    private readonly IPendingDeviceReplacementLookupService? _pendingReplacementLookup;

    public TrustedDeviceStatusService(
        ITrustedDeviceRepository deviceRepository,
        IPendingDeviceReplacementLookupService? pendingReplacementLookup = null)
    {
        _deviceRepository = deviceRepository ?? throw new ArgumentNullException(nameof(deviceRepository));
        _pendingReplacementLookup = pendingReplacementLookup;
    }

    public async Task<TrustedDeviceStatus> GetStatusAsync(
        Guid userId,
        Guid employeeId,
        Guid organizationId,
        CancellationToken cancellationToken = default)
    {
        var active = await _deviceRepository.GetActiveByEmployeeAsync(organizationId, employeeId, cancellationToken);
        if (active != null)
        {
            bool hasPendingReplacement = _pendingReplacementLookup != null &&
                await _pendingReplacementLookup.HasPendingReplacementAsync(organizationId, employeeId, cancellationToken);

            return new TrustedDeviceStatus(
                DeviceId: active.Id,
                DeviceName: active.DeviceName,
                DeviceType: active.Platform,
                IsCurrentDeviceTrusted: true,
                ApprovalStatus: "Approved",
                IsAttendanceAllowed: true,
                RegistrationDateUtc: active.CreatedAtUtc,
                ApprovalDateUtc: active.ActivatedAtUtc ?? active.CreatedAtUtc,
                PendingRequestStatus: hasPendingReplacement ? "Pending" : null,
                RejectionReason: null,
                StatusMessage: hasPendingReplacement
                    ? "دستگاه جاری تأیید شده است و درخواست تغییر دستگاه در انتظار تأیید مدیر مرکز است."
                    : "دستگاه جاری تأیید شده است.");
        }

        var devices = await _deviceRepository.GetByEmployeeAsync(organizationId, employeeId, cancellationToken);
        var latest = devices.OrderByDescending(d => d.CreatedAtUtc).FirstOrDefault();

        if (latest == null)
        {
            return new TrustedDeviceStatus(
                ApprovalStatus: "Unknown",
                StatusMessage: "هیچ دستگاه ثبت‌شده‌ای یافت نشد.");
        }

        string status = latest.Status switch
        {
            "Revoked" => "Revoked",
            "Deactivated" => "Revoked",
            "Replaced" => "Revoked",
            "Rejected" => "Rejected",
            "Pending" => "Pending",
            _ => "Unknown"
        };

        return new TrustedDeviceStatus(
            DeviceId: latest.Id,
            DeviceName: latest.DeviceName,
            DeviceType: latest.Platform,
            IsCurrentDeviceTrusted: false,
            ApprovalStatus: status,
            IsAttendanceAllowed: false,
            RegistrationDateUtc: latest.CreatedAtUtc,
            ApprovalDateUtc: latest.ActivatedAtUtc,
            PendingRequestStatus: status == "Pending" ? "Pending" : null,
            RejectionReason: latest.RevocationReason ?? latest.DeactivationReason ?? latest.ReplacementReason,
            StatusMessage: status == "Pending"
                ? "دستگاه در انتظار تأیید مدیر مرکز است."
                : "دستگاه جاری تأیید نشده است.");
    }
}
