namespace AriaHR.Shared.Contracts.Reporting;

/// <summary>
/// One incomplete attendance row exposed by the Attendance module for reporting.
/// An incomplete record is an attendance record with a check-in but no check-out.
/// </summary>
public sealed record IncompleteAttendanceItemData(
    Guid AttendanceId,
    Guid EmployeeId,
    Guid OrganizationId,
    DateTime CheckInTime,
    Guid? WorkLocationId,
    string Status,
    string Method);

/// <summary>
/// One page of incomplete attendance rows.
/// </summary>
public sealed record IncompleteAttendancePageData(
    IReadOnlyList<IncompleteAttendanceItemData> Items,
    int TotalCount);

/// <summary>
/// Read-only incomplete attendance data exposed by the Attendance module for reporting.
/// </summary>
public interface IAttendanceReportingReadService
{
    Task<IncompleteAttendancePageData> GetIncompleteAttendanceAsync(
        Guid? organizationId,
        DateOnly? startDate,
        DateOnly? endDate,
        CancellationToken cancellationToken = default);

    Task<IncompleteAttendancePageData> GetIncompleteAttendanceAsync(
        Guid? organizationId,
        DateOnly? startDate,
        DateOnly? endDate,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<IncompleteAttendancePageData> GetIncompleteAttendanceAsync(
        Guid? organizationId,
        DateOnly? startDate,
        DateOnly? endDate,
        int page,
        int pageSize,
        Guid? employeeId,
        CancellationToken cancellationToken = default);
}