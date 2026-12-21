using AriaHR.Shared;

namespace AriaHR.Modules.Attendance.Domain.Entities;

/// <summary>
/// Immutable audit trail for attendance corrections.
/// Rows are only inserted and never updated or deleted.
/// </summary>
public class AttendanceCorrectionAudit : BaseEntity
{
    public Guid OrganizationId { get; set; }
    public Guid? CorrectionRequestId { get; set; }
    public Guid? AttendanceRecordId { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid ActorUserId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string? Decision { get; set; }
    public string? Reason { get; set; }
    public string? CorrelationId { get; set; }
    public DateTime OccurredAtUtc { get; set; }

    /// <summary>JSON snapshot of the original attendance evidence.</summary>
    public string? OriginalAttendanceJson { get; set; }

    public DateTime? OriginalCheckInTimeUtc { get; set; }
    public DateTime? OriginalCheckOutTimeUtc { get; set; }
    public string? OriginalMethod { get; set; }
    public string? OriginalDeviceInfo { get; set; }

    public DateTime? RequestedCheckInTimeUtc { get; set; }
    public DateTime? RequestedCheckOutTimeUtc { get; set; }
    public DateTime? EffectiveCheckInTimeUtc { get; set; }
    public DateTime? EffectiveCheckOutTimeUtc { get; set; }
}
