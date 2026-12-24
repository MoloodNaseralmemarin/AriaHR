namespace AriaHR.Modules.Organization.Application.DTOs;

public class EmployeeDto
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid OrganizationId { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string PersonnelCode { get; set; } = string.Empty;
    public string NationalCode { get; set; } = string.Empty;
    public DateOnly BirthDate { get; set; }
    public DateOnly HireDate { get; set; }
    public string? Gender { get; set; }
    public bool IsActive { get; set; }
    public string? ProfileImageUrl { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public Guid? CreatedByUserId { get; set; }
    public List<EmployeeDeviceDto> Devices { get; set; } = new();

    public bool IsOnApprovedLeave { get; set; }
    public string? CurrentLeaveType { get; set; }
    public TimeOnly? LeaveStartTime { get; set; }
    public TimeOnly? LeaveEndTime { get; set; }
}
