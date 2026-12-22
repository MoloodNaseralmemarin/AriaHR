namespace AriaHR.Modules.Reporting.Application.DTOs;

/// <summary>
/// One incomplete attendance row returned by the attendance reporting endpoint.
/// </summary>
public sealed record IncompleteAttendanceReportItemDto(
    Guid AttendanceId,
    Guid EmployeeId,
    string FirstName,
    string LastName,
    string PersonnelCode,
    Guid OrganizationId,
    DateTime CheckInTime,
    Guid? WorkLocationId,
    string Status,
    string Method,
    string? ProfileImageUrl);