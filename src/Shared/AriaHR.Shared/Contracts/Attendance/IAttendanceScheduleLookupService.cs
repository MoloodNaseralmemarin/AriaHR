namespace AriaHR.Shared.Contracts.Attendance;

/// <summary>
/// One scheduled shift assignment of an employee for a local date.
/// Exposed by the Scheduling module to other modules without leaking its entities.
/// </summary>
public sealed record AttendanceScheduleEntry(
    Guid ShiftAssignmentId,
    Guid OrganizationId,
    Guid EmployeeId,
    Guid ShiftId,
    string ShiftName,
    TimeOnly StartTime,
    TimeOnly EndTime,
    bool IsShiftActive,
    string AssignmentStatus,
    DateOnly Date);

/// <summary>
/// Read-only scheduling data used by attendance reminders and detection.
/// </summary>
public interface IAttendanceScheduleLookupService
{
    Task<IReadOnlyList<AttendanceScheduleEntry>> GetAssignmentsForDateAsync(
        Guid? organizationId,
        DateOnly localDate,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AttendanceScheduleEntry>> GetAssignmentsForEmployeeBetweenAsync(
        Guid employeeId,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken = default);

    Task<bool> IsHolidayAsync(
        Guid organizationId,
        DateOnly localDate,
        CancellationToken cancellationToken = default);
}
