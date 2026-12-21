using AriaHR.Modules.Attendance.Domain.Enums;
using AriaHR.Shared;

namespace AriaHR.Modules.Attendance.Domain.Entities;

/// <summary>
/// Explicit incomplete-attendance record. Original attendance events are preserved.
/// </summary>
public class AttendanceIncompleteFlag : BaseEntity
{
    public Guid OrganizationId { get; set; }
    public Guid EmployeeId { get; set; }
    public DateOnly AttendanceDate { get; set; }
    public Guid? ShiftId { get; set; }
    public Guid? AttendanceRecordId { get; set; }
    public IncompleteAttendanceReason Reason { get; set; }
    public string Status { get; set; } = "Open";
    public DateTime DetectedAtUtc { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
    public string DedupeKey { get; set; } = string.Empty;
}
