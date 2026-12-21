using AriaHR.Shared;

namespace AriaHR.Modules.Attendance.Domain.Entities;

/// <summary>
/// Center-level SMS notification policy controlled by System Admin.
/// </summary>
public class CenterSmsPolicy : BaseEntity
{
    public Guid OrganizationId { get; set; }
    public Guid CenterId { get; set; }
    public bool SmsEnabled { get; set; }
    public bool LateArrivalSmsEnabled { get; set; } = true;
    public bool MissingCheckInSmsEnabled { get; set; } = true;
    public bool MissingCheckOutSmsEnabled { get; set; } = true;
    public bool AttendanceReminderSmsEnabled { get; set; } = true;
    public bool CorrectionRequestSmsEnabled { get; set; } = true;
    public int GracePeriodMinutes { get; set; } = 10;
    public int CheckInFirstMinutes { get; set; } = 5;
    public int CheckInSecondMinutes { get; set; } = 15;
    public int CheckOutFirstMinutes { get; set; } = 5;
    public int CheckOutSecondMinutes { get; set; } = 15;
    public int MaxReminderAttempts { get; set; } = 3;
    public TimeOnly? NotificationStartHour { get; set; }
    public TimeOnly? NotificationEndHour { get; set; }
    public string RecipientPolicy { get; set; } = "Employee";
    public bool ManagerNotificationsEnabled { get; set; }
    public string TimeZoneId { get; set; } = "Asia/Tehran";
}