using AriaHR.Shared;

namespace AriaHR.Modules.Identity.Domain.Entities;

/// <summary>
/// Single-use challenge issued to a device to prove possession of its private key during attendance.
/// A challenge is either bound to an existing trusted device (purpose "Attendance") or carries the
/// registration data for the first attendance binding (purpose "AttendanceBinding", no device yet).
/// </summary>
public class DeviceChallenge : BaseEntity
{
    public Guid? TrustedDeviceId { get; set; }
    public TrustedDevice? TrustedDevice { get; set; }

    public Guid OrganizationId { get; set; }
    public Guid UserId { get; set; }

    /// <summary>SHA-256 hash of the client device identifier. Null only for legacy challenges.</summary>
    public string? DeviceIdentifierHash { get; set; }

    public string NonceHash { get; set; } = string.Empty;
    public string Purpose { get; set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? ConsumedAtUtc { get; set; }

    /// <summary>Pending device key material for an "AttendanceBinding" challenge. Never returned in responses.</summary>
    public string? RegistrationPublicKey { get; set; }
    public string? RegistrationKeyAlgorithm { get; set; }
    public string? RegistrationPlatform { get; set; }
    public string? RegistrationDeviceName { get; set; }
}
