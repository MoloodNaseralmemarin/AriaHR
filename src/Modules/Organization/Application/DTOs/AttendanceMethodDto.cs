using AriaHR.Shared.Enums;

namespace AriaHR.Modules.Organization.Application.DTOs;

public class AttendanceMethodResponseDto
{
    public Guid OrganizationId { get; set; }
    public AttendanceMethod AttendanceMethod { get; set; }
}

public class UpdateAttendanceMethodRequest
{
    public AttendanceMethod AttendanceMethod { get; set; }
}
