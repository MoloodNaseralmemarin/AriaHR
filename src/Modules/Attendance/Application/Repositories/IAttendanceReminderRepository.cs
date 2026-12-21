using AriaHR.Modules.Attendance.Domain.Entities;

namespace AriaHR.Modules.Attendance.Application.Repositories;

public interface IAttendanceReminderRepository
{
    Task<AttendanceReminderPolicy?> GetPolicyAsync(Guid organizationId, bool tracking = false, CancellationToken cancellationToken = default);
    Task AddPolicyAsync(AttendanceReminderPolicy policy, CancellationToken cancellationToken = default);
    void UpdatePolicy(AttendanceReminderPolicy policy);

    Task<bool> DispatchExistsAsync(string dedupeKey, CancellationToken cancellationToken = default);
    Task AddDispatchAsync(AttendanceReminderDispatch dispatch, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AttendanceReminderDispatch>> GetPendingDueAsync(DateTime nowUtc, int limit, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AttendanceReminderDispatch>> GetDispatchesForEmployeeDateAsync(Guid employeeId, DateOnly attendanceDate, CancellationToken cancellationToken = default);
    Task<AttendanceReminderDispatch?> GetDispatchByIdAsync(Guid id, bool tracking = false, CancellationToken cancellationToken = default);
    bool TryClaimForDispatch(AttendanceReminderDispatch dispatch);
    void UpdateDispatch(AttendanceReminderDispatch dispatch);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
