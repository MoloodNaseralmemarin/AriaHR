using AriaHR.Shared.Enums;

namespace AriaHR.Modules.Organization.Application.DTOs;

public class AttendanceMethodResponseDto
{
    public Guid OrganizationId { get; set; }

    /// <summary>
    /// GPS_ONLY (1) or GPS_AND_QR (2), configured independently for the center.
    /// </summary>
    public AttendanceMethod AttendanceMethod { get; set; }
}

public class UpdateAttendanceMethodRequest
{
    /// <summary>
    /// GPS_ONLY (1) or GPS_AND_QR (2). Any other value is rejected with a validation error.
    /// </summary>
    public AttendanceMethod AttendanceMethod { get; set; }
}
