using AriaHR.Shared;

namespace AriaHR.Modules.Attendance.Domain.Entities;

/// <summary>
/// Records that a reminder was delivered, preventing duplicate delivery.
/// </summary>
public class AttendanceReminderDelivery : BaseEntity
{
    public Guid OrganizationId { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid? ShiftId { get; set; }
    public DateOnly AttendanceDate { get; set; }
    public string ReminderKind { get; set; } = string.Empty; // CheckIn or CheckOut
    public int Stage { get; set; } // 1 or 2
    public DateTime ScheduledAtUtc { get; set; }
    public DateTime? DeliveredAtUtc { get; set; }
    public bool Cancelled { get; set; }
}