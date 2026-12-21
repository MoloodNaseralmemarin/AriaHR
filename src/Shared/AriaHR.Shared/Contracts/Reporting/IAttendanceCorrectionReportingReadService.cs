namespace AriaHR.Shared.Contracts.Reporting;

public sealed record AttendanceCorrectionReportItemData(
    Guid RequestId,
    Guid OrganizationId,
    Guid EmployeeId,
    DateOnly AttendanceDate,
    string CorrectionType,
    string Status,
    string Reason,
    bool RequiresAdditionalReview,
    bool IsClosedPeriod,
    DateTime SubmittedAtUtc,
    Guid? ReviewerUserId,
    DateTime? ReviewedAtUtc,
    string? RejectionReason,
    DateTime? RequestedCheckInTimeUtc,
    DateTime? RequestedCheckOutTimeUtc);

public sealed record AttendanceCorrectionReportPageData(
    IReadOnlyList<AttendanceCorrectionReportItemData> Items,
    int TotalCount);

public sealed record RepeatedMissedAttendanceData(
    Guid EmployeeId,
    Guid OrganizationId,
    int MissedCount);

public sealed record CenterIncompleteRateData(
    Guid OrganizationId,
    int TotalAttendanceRecords,
    int IncompleteCount,
    decimal IncompleteRate);

public interface IAttendanceCorrectionReportingReadService
{
    Task<AttendanceCorrectionReportPageData> GetCorrectionsAsync(
        Guid? organizationId,
        string? status,
        DateOnly? startDate,
        DateOnly? endDate,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RepeatedMissedAttendanceData>> GetRepeatedMissedAttendanceAsync(
        Guid? organizationId,
        DateOnly? startDate,
        DateOnly? endDate,
        int minimumMissedCount,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CenterIncompleteRateData>> GetCenterIncompleteRatesAsync(
        Guid? organizationId,
        DateOnly? startDate,
        DateOnly? endDate,
        CancellationToken cancellationToken = default);

    Task<AttendanceCorrectionReportPageData> GetOverdueReviewsAsync(
        Guid? organizationId,
        DateTime overdueBeforeUtc,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}
