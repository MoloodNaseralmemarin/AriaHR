using AriaHR.Modules.Organization.Domain.Enums;
using AriaHR.Shared;
using AriaHR.Shared.Enums;

namespace AriaHR.Modules.Organization.Domain.Entities;

/// <summary>
/// Organization entity representing a tenant.
/// </summary>
public class Organization : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string? NationalIdentifier { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }

    public string? ManagerFirstName { get; set; }

    public string? ManagerLastName { get; set; }

    public string? ManagerMobile { get; set; }
    public bool IsActive { get; set; }

    /// <summary>
    /// Reason recorded when a system administrator deactivates the center.
    /// Cleared when the center is activated again.
    /// </summary>
    public string? DeactivationReason { get; set; }

    public OrganizationType OrganizationType { get; set; }

    /// <summary>
    /// Center-level attendance method selected by the Center Manager.
    /// Defaults to GPS + QR so centers created before the setting existed keep their current behaviour.
    /// </summary>
    public AttendanceMethod AttendanceMethod { get; set; } = AttendanceMethod.GpsAndQr;
    public OrganizationType Type { get => OrganizationType; set => OrganizationType = value; }

    public ICollection<Branch> Branches { get; set; } = new List<Branch>();
    public ICollection<Department> Departments { get; set; } = new List<Department>();
    public ICollection<Position> Positions { get; set; } = new List<Position>();
    public ICollection<Employee> Employees { get; set; } = new List<Employee>();
    public ICollection<WorkLocation> WorkLocations { get; set; } = new List<WorkLocation>();
}
