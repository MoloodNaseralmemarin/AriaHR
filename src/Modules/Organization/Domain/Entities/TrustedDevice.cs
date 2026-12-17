using AriaHR.Shared;

namespace AriaHR.Modules.Organization.Domain.Entities;

/// <summary>
/// TrustedDevice entity representing a cryptographically verified device bound to an employee.
/// Only one active device per employee is allowed.
/// </summary>
public class TrustedDevice : BaseEntity
{
    /// <summary>
    /// The employee this device is bound to.
    /// </summary>
    public Guid EmployeeId { get; set; }

    /// <summary>
    /// The cryptographic device identifier (e.g. device fingerprint or registration ID).
    /// Never trust client-provided values; always validate via challenge/signature.
    /// </summary>
    public string DeviceId { get; set; } = string.Empty;

    /// <summary>
    /// The timestamp when the device was registered/cryptographically validated.
    /// </summary>
    public DateTime RegisteredAtUtc { get; set; }

    /// <summary>
    /// The timestamp when the device was revoked (null if still active).
    /// </summary>
    public DateTime? RevokedAtUtc { get; set; }

    /// <summary>
    /// Navigation property to the employee.
    /// </summary>
    public Employee Employee { get; set; } = null!;
}