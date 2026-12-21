using AriaHR.Shared;

namespace AriaHR.Modules.Attendance.Domain.Entities;

/// <summary>
/// Organization-level attendance reminder and correction configuration.
/// Missing row means the documented defaults apply.
/// </summary>
public class AttendanceReminderPolicy : BaseEntity
{
    public Guid OrganizationId { get; set; }
    public bool RemindersEnabled { get; set; } = true;
    public int CheckInFirstMinutes { get; set; } = 5;
    public int CheckInSecondMinutes { get; set; } = 15;
    public int CheckOutFirstMinutes { get; set; } = 5;
    public int CheckOutSecondMinutes { get; set; } = 15;
    public int CorrectionDeadlineWorkingDays { get; set; } = 3;
    public int MonthlyCorrectionAllowance { get; set; } = 2;
    public string TimeZoneId { get; set; } = "Asia/Tehran";
    public DateOnly? ClosedPeriodCutoffDate { get; set; }
}
