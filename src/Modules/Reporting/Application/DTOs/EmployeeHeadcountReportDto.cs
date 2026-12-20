namespace AriaHR.Modules.Reporting.Application.DTOs;

/// <summary>
/// Headcount summary. OrganizationId is null when the report covers all organizations.
/// </summary>
public sealed record EmployeeHeadcountReportDto(
    Guid? OrganizationId,
    int ActiveCount,
    int InactiveCount,
    int TotalCount);
