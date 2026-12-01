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
    public bool IsActive { get; set; } = true;
    public bool RemoveProfileImage { get; set; }
    public IFormFile? ProfileImage { get; set; }
}
