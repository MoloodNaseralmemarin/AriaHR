namespace AriaHR.Shared.Services;

/// <summary>
/// Status information for an employee's trusted device.
/// Cryptographic material is never included.
/// </summary>
public sealed record TrustedDeviceStatus(
    Guid? DeviceId = null,
    string? DeviceName = null,
    string? DeviceType = null,
    bool IsCurrentDeviceTrusted = false,
    string ApprovalStatus = "Unknown",
    bool IsAttendanceAllowed = false,
    DateTime? RegistrationDateUtc = null,
    DateTime? ApprovalDateUtc = null,
    string? PendingRequestStatus = null,
    string? RejectionReason = null,
    string? StatusMessage = null);

/// <summary>
/// Cross-module contract used by Attendance to expose an employee's current device approval status.
/// Implemented in Identity.
/// </summary>
public interface ITrustedDeviceStatusService
{
    Task<TrustedDeviceStatus> GetStatusAsync(
        Guid userId,
        Guid employeeId,
        Guid organizationId,
        CancellationToken cancellationToken = default);
}