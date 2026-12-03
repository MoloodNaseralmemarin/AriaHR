using AriaHR.Modules.Organization.Domain.Enums;
using AriaHR.Shared.Enums;

namespace AriaHR.Modules.Organization.Application.DTOs;

public class OrganizationDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string? NationalIdentifier { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }

    public string? ManagerFirstName { get; set; }

    public string? ManagerLastName { get; set; }

    public string? ManagerMobile { get; set; }

    /// <summary>Identity user id of the center manager, when an account exists.</summary>
    public Guid? ManagerUserId { get; set; }

    /// <summary>
    /// True only when a manager account exists for the registered mobile number,
    /// is active, and still carries the CenterManager role.
    /// </summary>
    public bool IsManagerLoginEnabled { get; set; }

    public bool IsActive { get; set; }

    /// <summary>
    /// Center-level attendance authentication method: GPS_ONLY (1) or GPS_AND_QR (2).
    /// </summary>
    public AttendanceMethod AttendanceMethod { get; set; }

    /// <summary>Persisted explanation for the last deactivation.</summary>
    public string? DeactivationReason { get; set; }

    public DateTime? UpdatedAtUtc { get; set; }

    public OrganizationType OrganizationType { get; set; }
    public OrganizationType Type { get => OrganizationType; set => OrganizationType = value; }
    public DateTime CreatedAtUtc { get; set; }
    public Guid? CreatedByUserId { get; set; }
}
