using AriaHR.Modules.Attendance.Domain.Enums;
using AriaHR.Shared;

namespace AriaHR.Modules.Attendance.Domain.Entities;

/// <summary>
/// Employee request to correct missing or incorrect attendance events.
/// Original attendance records are never modified by this entity.
/// </summary>
public class AttendanceCorrectionRequest : BaseEntity
{
    public Guid OrganizationId { get; set; }
    public Guid EmployeeId { get; set; }
    public DateOnly AttendanceDate { get; set; }
    public Guid? ShiftId { get; set; }
    public Guid? AttendanceRecordId { get; set; }
    public CorrectionType CorrectionType { get; set; }
    public DateTime? RequestedCheckInTimeUtc { get; set; }
    public DateTime? RequestedCheckOutTimeUtc { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTime SubmittedAtUtc { get; set; }
    public CorrectionRequestStatus Status { get; set; } = CorrectionRequestStatus.Pending;
    public Guid? ReviewerUserId { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public string? RejectionReason { get; set; }
    public string? ReviewNotes { get; set; }
    public bool RequiresAdditionalReview { get; set; }
    public bool IsClosedPeriod { get; set; }
    public string? CorrelationId { get; set; }

    /// <summary>Optimistic concurrency token for concurrent review protection.</summary>
    public int Version { get; set; }
}
