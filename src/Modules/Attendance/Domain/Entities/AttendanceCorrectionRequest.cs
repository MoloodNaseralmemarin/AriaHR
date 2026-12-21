using AriaHR.Shared;

namespace AriaHR.Modules.Attendance.Domain.Entities;

/// <summary>
/// Represents an employee request to correct a missing or incorrect attendance event.
/// </summary>
public class AttendanceCorrectionRequest : BaseEntity
{
    public Guid OrganizationId { get; set; }
    public Guid CenterId { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid? AttendanceRecordId { get; set; }
    public DateOnly AttendanceDate { get; set; }
    public Guid? ShiftId { get; set; }
    public string CorrectionType { get; set; } = string.Empty;
    public DateTime? RequestedCheckInTimeUtc { get; set; }
    public DateTime? RequestedCheckOutTimeUtc { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTime SubmittedAtUtc { get; set; }
    public string Status { get; set; } = "Pending";
    public Guid? ReviewerUserId { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public string? RejectionReason { get; set; }
    public string? ReviewerNotes { get; set; }
    public bool RequiresEscalation { get; set; }
    public bool IsManualCorrection { get; set; } = true;
}