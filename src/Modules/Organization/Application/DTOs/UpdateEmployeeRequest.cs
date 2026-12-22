using Microsoft.AspNetCore.Http;

namespace AriaHR.Modules.Organization.Application.DTOs;

/// <summary>
/// Body of <c>PUT /api/organizations/employees/{employeeId}</c>.
/// Attendance identity fields (name/phone) stay owned by the Identity module.
/// </summary>
public class UpdateEmployeeRequest
{
    public Guid? OrganizationId { get; set; }
    public string PersonnelCode { get; set; } = string.Empty;
    public string NationalCode { get; set; } = string.Empty;
    public DateOnly BirthDate { get; set; }
    public DateOnly HireDate { get; set; }
    public string? Gender { get; set; }

    /// <summary>
    /// Optional. Omitted (null) leaves the current address unchanged. An empty or
    /// whitespace value clears the address to null, and a non-empty value must be a
    /// valid email that no other live user owns.
    /// </summary>
    public string? Email { get; set; }

    /// <summary>
    /// Optional: when omitted the employee keeps its current activation state, because a
    /// request that only edits identity data must not silently reactivate a suspended
    /// employee (and their login). Use the activate/deactivate endpoints to change it.
    /// </summary>
    public bool? IsActive { get; set; }
    public bool RemoveProfileImage { get; set; }
    public IFormFile? ProfileImage { get; set; }
}
