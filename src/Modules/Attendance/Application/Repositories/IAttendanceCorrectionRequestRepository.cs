using AriaHR.Modules.Attendance.Domain.Entities;

namespace AriaHR.Modules.Attendance.Application.Repositories;

public interface IAttendanceCorrectionRequestRepository
{
    Task<AttendanceCorrectionRequest?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AttendanceCorrectionRequest>> GetByEmployeeIdAsync(Guid employeeId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AttendanceCorrectionRequest>> GetPendingByScopeAsync(Guid organizationId, Guid? centerId, CancellationToken cancellationToken = default);
    Task<bool> HasPendingForEmployeeAndDateAsync(Guid employeeId, DateOnly date, CancellationToken cancellationToken = default);
    Task<int> CountByEmployeeInMonthAsync(Guid employeeId, int year, int month, CancellationToken cancellationToken = default);
    Task AddAsync(AttendanceCorrectionRequest entity, CancellationToken cancellationToken = default);
    Task UpdateAsync(AttendanceCorrectionRequest entity, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}