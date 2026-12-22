using AriaHR.Modules.Scheduling.Application.Repositories;
using AriaHR.Modules.Scheduling.Domain.Entities;
using AriaHR.Modules.Scheduling.Infrastructure.Persistence;
using AriaHR.Shared.Contracts.Attendance;
using Microsoft.EntityFrameworkCore;

namespace AriaHR.Modules.Scheduling.Infrastructure.Services;

public sealed class AttendanceScheduleLookupService : IAttendanceScheduleLookupService
{
    private readonly IShiftAssignmentRepository _repository;
    private readonly SchedulingDbContext? _dbContext;

    public AttendanceScheduleLookupService(IShiftAssignmentRepository repository, SchedulingDbContext? dbContext = null)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _dbContext = dbContext;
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
            // Background processing needs all organizations' assignments for the date.
            assignments = await _repository.GetAllCalendarAssignmentsAsync(localDate, localDate, cancellationToken);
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

    public async Task<bool> IsHolidayAsync(Guid organizationId, DateOnly localDate, CancellationToken cancellationToken = default)
    {
        if (_dbContext == null || organizationId == Guid.Empty)
        {
            return false;
        }

        return await _dbContext.Holidays.AsNoTracking().AnyAsync(
            h => !h.IsDeleted && h.OrganizationId == organizationId && h.Date == localDate,
            cancellationToken);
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