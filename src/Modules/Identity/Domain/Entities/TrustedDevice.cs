using AriaHR.Shared;

namespace AriaHR.Modules.Identity.Domain.Entities;

/// <summary>
/// TrustedDevice entity representing a registered device that can authorize
/// employee attendance. Only the public key is stored; the private key never
/// leaves the client device.
/// </summary>
public class TrustedDevice : BaseEntity
{
    public Guid OrganizationId { get; set; }
    public Guid EmployeeId { get; set; }

    public Guid UserId { get; set; }
    public User? User { get; set; }

    public string Platform { get; set; } = string.Empty;
    public string? DeviceName { get; set; }
    public string? OsVersion { get; set; }
    public string? AppVersion { get; set; }

    public string PublicKey { get; set; } = string.Empty;
    public string KeyAlgorithm { get; set; } = string.Empty;
    public string PublicKeyThumbprint { get; set; } = string.Empty;

    /// <summary>SHA-256 hash of the client-generated device identifier. The raw identifier is never stored.</summary>
    public string? DeviceIdentifierHash { get; set; }

    public string? AttestationType { get; set; }
    public DateTime? AttestationVerifiedAtUtc { get; set; }

    public string Status { get; set; } = string.Empty;

    public DateTime? ActivatedAtUtc { get; set; }
    public Guid? ActivatedByUserId { get; set; }

    public DateTime? DeactivatedAtUtc { get; set; }
    public Guid? DeactivatedByUserId { get; set; }
    public string? DeactivationReason { get; set; }

    public DateTime? ReplacedAtUtc { get; set; }
    public Guid? ReplacedByUserId { get; set; }
    public string? ReplacementReason { get; set; }

    public Guid? ReplacedByDeviceId { get; set; }
    public TrustedDevice? ReplacedByDevice { get; set; }

    public DateTime? RevokedAtUtc { get; set; }
    public Guid? RevokedByUserId { get; set; }
    public string? RevocationReason { get; set; }

    public DateTime? LastSeenAtUtc { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}
