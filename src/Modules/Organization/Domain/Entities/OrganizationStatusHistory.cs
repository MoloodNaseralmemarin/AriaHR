using AriaHR.Shared;

namespace AriaHR.Modules.Organization.Domain.Entities;

/// <summary>
/// Immutable audit record for every organization status change.
/// </summary>
public class OrganizationStatusHistory : BaseEntity
{
    public Guid OrganizationId { get; set; }
    public bool IsActive { get; set; }
    public string? Reason { get; set; }
    public DateTime ChangedAtUtc { get; set; }
    public Guid? ChangedByUserId { get; set; }

    public Domain.Entities.Organization? Organization { get; set; }
}