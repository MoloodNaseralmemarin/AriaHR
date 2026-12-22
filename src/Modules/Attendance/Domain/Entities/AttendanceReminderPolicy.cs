using AriaHR.Shared;

namespace AriaHR.Modules.Attendance.Domain.Entities;

/// <summary>
/// Configurable reminder policy at organization/center level.
/// </summary>
public class AttendanceReminderPolicy : BaseEntity
{
    public Guid OrganizationId { get; set; }
    public Guid? CenterId { get; set; }
    public int CheckInFirstReminderMinutes { get; set; } = 5;
    public int CheckInSecondReminderMinutes { get; set; } = 15;
    public int CheckOutFirstReminderMinutes { get; set; } = 5;
    public int CheckOutSecondReminderMinutes { get; set; } = 15;
    public int CorrectionRequestDeadlineWorkingDays { get; set; } = 3;
    public int CorrectionRequestsPerMonthWithoutEscalation { get; set; } = 2;
    public bool IsActive { get; set; } = true;
    public string TimeZoneId { get; set; } = "Asia/Tehran";
}