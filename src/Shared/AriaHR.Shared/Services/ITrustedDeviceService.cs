using System.Threading.Tasks;

namespace AriaHR.Shared.Services;

/// <summary>
/// Service for managing trusted device operations across modules.
/// </summary>
public interface ITrustedDeviceService
{
    /// <summary>
    /// Gets the employee's active (non-revoked) trusted device, or null if none exists.
    /// </summary>
    Task<TrustedDevice?> GetActiveDeviceAsync(Guid employeeId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Registers a new trusted device for the employee.
    /// If the employee already has an active device, the operation fails.
    /// </summary>
    Task<TrustedDevice> RegisterDeviceAsync(Guid employeeId, string deviceId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Revokes the employee's current trusted device.
    /// </summary>
    Task<TrustedDevice> RevokeDeviceAsync(Guid employeeId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Atomically revokes the active device and activates a new device for the employee.
    /// </summary>
    Task<TrustedDevice> ReplaceDeviceAsync(Guid employeeId, string newDeviceId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Validates that a device identifier matches the employee's active trusted device.
    /// </summary>
    Task<bool> ValidateDeviceAsync(Guid employeeId, string deviceId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Represents a trusted device bound to an employee.
/// </summary>
public class TrustedDevice
{
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public string DeviceId { get; set; } = string.Empty;
    public DateTime RegisteredAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
}