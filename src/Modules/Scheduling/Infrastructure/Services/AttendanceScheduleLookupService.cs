using AriaHR.Modules.Scheduling.Application.Repositories;
using AriaHR.Modules.Scheduling.Domain.Entities;
using AriaHR.Shared.Contracts.Attendance;
using Microsoft.EntityFrameworkCore;

namespace AriaHR.Modules.Scheduling.Infrastructure.Services;

public sealed class AttendanceScheduleLookupService : IAttendanceScheduleLookupService
{
    private readonly IShiftAssignmentRepository _repository;

    public AttendanceScheduleLookupService(IShiftAssignmentRepository repository)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
    }

    public async Task<IReadOnlyList<AttendanceScheduleEntry>> GetAssignmentsForDateAsync(
        Guid? organizationId,
        DateOnly localDate,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<ShiftAssignment> assignments;

        if (organizationId.HasValue && organizationId.Value != Guid.Empty)
        {
            assignments = await _repository.GetCalendarAssignmentsAsync(organizationId.Value, localDate, localDate, cancellationToken);
        }
        else
        {
            // Fall back: no cross-org query available; return empty to avoid leaking tenants.
            assignments = Array.Empty<ShiftAssignment>();
        }

        return assignments.Select(Map).ToList();
    }

    public async Task<IReadOnlyList<AttendanceScheduleEntry>> GetAssignmentsForEmployeeBetweenAsync(
        Guid employeeId,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken = default)
    {
        var assignments = await _repository.GetByEmployeeAndDateRangeAsync(employeeId, startDate, endDate, cancellationToken);
        return assignments.Select(Map).ToList();
    }

    public Task<bool> IsHolidayAsync(Guid organizationId, DateOnly localDate, CancellationToken cancellationToken = default)
    {
        // Holiday calendar is not available in this module; default to non-holiday.
        return Task.FromResult(false);
    }

    private static AttendanceScheduleEntry Map(ShiftAssignment assignment)
    {
        var shift = assignment.Shift;
        return new AttendanceScheduleEntry(
            assignment.Id,
            assignment.OrganizationId,
            assignment.EmployeeId,
            assignment.ShiftId,
            shift?.Name ?? string.Empty,
            shift?.StartTime ?? TimeOnly.MinValue,
            shift?.EndTime ?? TimeOnly.MinValue,
            shift?.IsActive ?? true,
            assignment.Status,
            assignment.Date);
    }
}