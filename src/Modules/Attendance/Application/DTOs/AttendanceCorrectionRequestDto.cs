namespace AriaHR.Modules.Attendance.Application.DTOs;

public class AttendanceCorrectionRequestDto
{
    public Guid Id { get; set; }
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
    public string Status { get; set; } = string.Empty;
    public Guid? ReviewerUserId { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public string? RejectionReason { get; set; }
    public bool RequiresEscalation { get; set; }
}

public class SubmitCorrectionRequestDto
{
    public Guid EmployeeId { get; set; }
    public Guid? AttendanceRecordId { get; set; }
    public DateOnly AttendanceDate { get; set; }
    public Guid? ShiftId { get; set; }
    public string CorrectionType { get; set; } = string.Empty;
    public DateTime? RequestedCheckInTimeUtc { get; set; }
    public DateTime? RequestedCheckOutTimeUtc { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public class ReviewCorrectionRequestDto
{
    public string Decision { get; set; } = string.Empty; // Approve/Reject/Return
    public string? RejectionReason { get; set; }
    public string? ReviewerNotes { get; set; }
    public DateTime? ApprovedCheckInTimeUtc { get; set; }
    public DateTime? ApprovedCheckOutTimeUtc { get; set; }
}