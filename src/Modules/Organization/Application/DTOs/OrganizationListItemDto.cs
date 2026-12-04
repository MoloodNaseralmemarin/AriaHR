using AriaHR.Modules.Organization.Domain.Enums;
using AriaHR.Shared.Enums;

namespace AriaHR.Modules.Organization.Application.DTOs;

public class OrganizationListItemDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public OrganizationType OrganizationType { get; set; }

    /// <summary>Center-level attendance authentication method.</summary>
    public AttendanceMethod AttendanceMethod { get; set; } = AttendanceMethod.GpsAndQr;

    public string? ManagerFullName { get; set; }
    public string? ManagerMobile { get; set; }
    public Guid? ManagerUserId { get; set; }
    /// <summary>
    /// True only when the registered manager mobile belongs to an active
    /// CenterManager account belonging to this organization.
    /// </summary>
    public bool IsManagerLoginEnabled { get; set; }
    public string? CenterPhone { get; set; }
    public bool IsActive { get; set; }
    public string? DeactivationReason { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
