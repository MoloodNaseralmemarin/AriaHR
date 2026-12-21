using AriaHR.Modules.Attendance.Domain.Enums;

namespace AriaHR.Modules.Attendance.Application.DTOs;

public class SubmitAttendanceCorrectionRequest
{
    public DateOnly AttendanceDate { get; set; }
    public Guid? ShiftId { get; set; }
    public Guid? AttendanceRecordId { get; set; }
    public CorrectionType CorrectionType { get; set; }
    public DateTime? RequestedCheckInTimeUtc { get; set; }
    public DateTime? RequestedCheckOutTimeUtc { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public class ReviewAttendanceCorrectionRequest
{
    public string Decision { get; set; } = string.Empty;
    public string? Reason { get; set; }
    public Guid? OrganizationId { get; set; }
}

public class AttendanceCorrectionRequestDto
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid EmployeeId { get; set; }
    public string? EmployeeFullName { get; set; }
    public DateOnly AttendanceDate { get; set; }
    public Guid? ShiftId { get; set; }
    public Guid? AttendanceRecordId { get; set; }
    public string CorrectionType { get; set; } = string.Empty;
    public DateTime? RequestedCheckInTimeUtc { get; set; }
    public DateTime? RequestedCheckOutTimeUtc { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTime SubmittedAtUtc { get; set; }
    public string Status { get; set; } = string.Empty;
    public Guid? ReviewerUserId { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public string? RejectionReason { get; set; }
    public string? ReviewNotes { get; set; }
    public bool RequiresAdditionalReview { get; set; }
    public bool IsClosedPeriod { get; set; }
    public string? CorrelationId { get; set; }
}

public class AttendanceCorrectionDetailDto : AttendanceCorrectionRequestDto
{
    public AttendanceRecordDto? OriginalAttendance { get; set; }
    public IReadOnlyList<AttendanceCorrectionAuditDto> AuditTrail { get; set; } = Array.Empty<AttendanceCorrectionAuditDto>();
}

public class AttendanceCorrectionAuditDto
{
    public Guid Id { get; set; }
    public string Action { get; set; } = string.Empty;
    public string? Decision { get; set; }
    public string? Reason { get; set; }
    public Guid ActorUserId { get; set; }
    public DateTime OccurredAtUtc { get; set; }
    public string? CorrelationId { get; set; }
    public DateTime? OriginalCheckInTimeUtc { get; set; }
    public DateTime? OriginalCheckOutTimeUtc { get; set; }
    public string? OriginalMethod { get; set; }
    public DateTime? RequestedCheckInTimeUtc { get; set; }
    public DateTime? RequestedCheckOutTimeUtc { get; set; }
    public DateTime? EffectiveCheckInTimeUtc { get; set; }
    public DateTime? EffectiveCheckOutTimeUtc { get; set; }
}

public class AttendanceCorrectionPageDto
{
    public IReadOnlyList<AttendanceCorrectionRequestDto> Items { get; set; } = Array.Empty<AttendanceCorrectionRequestDto>();
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
    public int TotalPages => TotalCount == 0 || PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}

public class AttendanceReminderPolicyDto
{
    public Guid OrganizationId { get; set; }
    public bool RemindersEnabled { get; set; }
    public int CheckInFirstMinutes { get; set; }
    public int CheckInSecondMinutes { get; set; }
    public int CheckOutFirstMinutes { get; set; }
    public int CheckOutSecondMinutes { get; set; }
    public int CorrectionDeadlineWorkingDays { get; set; }
    public int MonthlyCorrectionAllowance { get; set; }
    public string TimeZoneId { get; set; } = "Asia/Tehran";
    public DateOnly? ClosedPeriodCutoffDate { get; set; }
}

public class UpdateAttendanceReminderPolicyRequest
{
    public Guid? OrganizationId { get; set; }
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

public class IncompleteAttendanceItemDto
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid EmployeeId { get; set; }
    public string? EmployeeFullName { get; set; }
    public DateOnly AttendanceDate { get; set; }
    public Guid? ShiftId { get; set; }
    public Guid? AttendanceRecordId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime DetectedAtUtc { get; set; }
}

public class IncompleteAttendancePageDto
{
    public IReadOnlyList<IncompleteAttendanceItemDto> Items { get; set; } = Array.Empty<IncompleteAttendanceItemDto>();
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
    public int TotalPages => TotalCount == 0 || PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}
