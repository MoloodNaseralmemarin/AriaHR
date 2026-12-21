namespace AriaHR.Modules.Attendance.Application.DTOs;

public class CenterSmsPolicyDto
{
    public Guid OrganizationId { get; set; }
    public Guid CenterId { get; set; }
    public bool SmsEnabled { get; set; }
    public bool LateArrivalSmsEnabled { get; set; }
    public bool MissingCheckInSmsEnabled { get; set; }
    public bool MissingCheckOutSmsEnabled { get; set; }
    public bool AttendanceReminderSmsEnabled { get; set; }
    public bool CorrectionRequestSmsEnabled { get; set; }
    public int GracePeriodMinutes { get; set; }
    public int CheckInFirstMinutes { get; set; }
    public int CheckInSecondMinutes { get; set; }
    public int CheckOutFirstMinutes { get; set; }
    public int CheckOutSecondMinutes { get; set; }
    public int MaxReminderAttempts { get; set; }
    public TimeOnly? NotificationStartHour { get; set; }
    public TimeOnly? NotificationEndHour { get; set; }
    public string RecipientPolicy { get; set; } = "Employee";
    public bool ManagerNotificationsEnabled { get; set; }
    public string TimeZoneId { get; set; } = "Asia/Tehran";
}

public class UpdateCenterSmsPolicyRequest : CenterSmsPolicyDto { }