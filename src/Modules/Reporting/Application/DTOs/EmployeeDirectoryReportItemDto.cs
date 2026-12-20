namespace AriaHR.Modules.Reporting.Application.DTOs;

/// <summary>
/// Directory row with only the fields needed to identify and display an employee.
/// </summary>
public sealed record EmployeeDirectoryReportItemDto(
    Guid EmployeeId,
    string FirstName,
    string LastName,
    string PersonnelCode,
    Guid OrganizationId,
    bool IsActive,
    string? ProfileImageUrl);
