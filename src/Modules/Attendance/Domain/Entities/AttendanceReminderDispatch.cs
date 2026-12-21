using AriaHR.Modules.Attendance.Domain.Enums;
using AriaHR.Shared;

namespace AriaHR.Modules.Attendance.Domain.Entities;

/// <summary>
/// Persistent reminder plan entry. The unique dedupe key guarantees that one reminder
/// stage is created at most once per employee, shift assignment and attendance date.
/// </summary>
public class AttendanceReminderDispatch : BaseEntity
{
    public Guid OrganizationId { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid ShiftId { get; set; }
    public Guid ShiftAssignmentId { get; set; }
    public DateOnly AttendanceDate { get; set; }
    public ReminderStage Stage { get; set; }
    public DateTime DueAtUtc { get; set; }
    public ReminderStatus Status { get; set; } = ReminderStatus.Pending;
    public DateTime? SentAtUtc { get; set; }
    public int Attempts { get; set; }
    public string? LastError { get; set; }
    public string DedupeKey { get; set; } = string.Empty;
    public Guid? NotificationId { get; set; }

    /// <summary>Delivery channel used for this dispatch (InApp, Sms, Both).</summary>
    public string DeliveryChannel { get; set; } = "InApp";

    /// <summary>SMS provider reference id when SMS is used.</summary>
    public string? SmsProviderReference { get; set; }

    /// <summary>SMS delivery status when SMS is used.</summary>
    public string? SmsStatus { get; set; }

    public AttendanceNotificationEventType EventType { get; set; } = AttendanceNotificationEventType.AttendanceReminder;
}
