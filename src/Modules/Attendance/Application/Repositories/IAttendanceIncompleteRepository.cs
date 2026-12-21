using AriaHR.Modules.Attendance.Domain.Entities;

namespace AriaHR.Modules.Attendance.Application.Repositories;

public interface IAttendanceIncompleteRepository
{
    Task<bool> FlagExistsAsync(string dedupeKey, CancellationToken cancellationToken = default);
    Task AddFlagAsync(AttendanceIncompleteFlag flag, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AttendanceIncompleteFlag>> GetFlagsForEmployeeAsync(Guid employeeId, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<AttendanceIncompleteFlag> Items, int TotalCount)> GetFlagsForScopeAsync(
        Guid? organizationId,
        Guid? employeeId,
        DateOnly? startDate,
        DateOnly? endDate,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
