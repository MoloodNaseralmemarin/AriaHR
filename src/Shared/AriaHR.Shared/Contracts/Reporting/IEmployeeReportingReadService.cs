namespace AriaHR.Shared.Contracts.Reporting;

/// <summary>
/// Read-only employee headcount data exposed by the Organization module for reporting.
/// </summary>
public sealed record EmployeeHeadcountData(
    Guid? OrganizationId,
    int ActiveCount,
    int InactiveCount,
    int TotalCount);

/// <summary>
/// One employee row for the directory report. Names are resolved separately from Identity.
/// </summary>
public sealed record EmployeeDirectoryItemData(
    Guid EmployeeId,
    Guid UserId,
    Guid OrganizationId,
    string PersonnelCode,
    bool IsActive,
    bool HasProfileImage);

public sealed record EmployeeDirectoryPageData(
    IReadOnlyList<EmployeeDirectoryItemData> Items,
    int TotalCount);

public interface IEmployeeReportingReadService
{
    /// <summary>
    /// Returns active, inactive and total employee counts.
    /// When <paramref name="organizationId"/> is null the counts cover all organizations.
    /// </summary>
    Task<EmployeeHeadcountData> GetEmployeeHeadcountAsync(
        Guid? organizationId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns one page of live employees ordered by personnel code, then employee id.
    /// When <paramref name="organizationId"/> is null the page covers all organizations.
    /// </summary>
    Task<EmployeeDirectoryPageData> GetEmployeeDirectoryAsync(
        Guid? organizationId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns employee directory rows for the requested employee ids.
    /// Missing or soft-deleted employees are omitted.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, EmployeeDirectoryItemData>> GetEmployeesByIdsAsync(
        IReadOnlyCollection<Guid> employeeIds,
        CancellationToken cancellationToken = default);
}