using AriaHR.Shared;

namespace AriaHR.Modules.Identity.Domain.Entities;

/// <summary>
/// Append-only audit record for a lifecycle event of a trusted device.
/// </summary>
public class TrustedDeviceHistory : BaseEntity
{
    public Guid TrustedDeviceId { get; set; }
    public TrustedDevice? TrustedDevice { get; set; }

    public Guid OrganizationId { get; set; }
    public Guid EmployeeId { get; set; }

    public string EventType { get; set; } = string.Empty;
    public string? FromStatus { get; set; }
    public string? ToStatus { get; set; }
    public string? ActorRole { get; set; }
    public string? Reason { get; set; }
    public Guid? RelatedDeviceId { get; set; }
    public string? Metadata { get; set; }
}
