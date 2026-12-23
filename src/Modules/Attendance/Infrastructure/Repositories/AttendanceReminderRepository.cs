using AriaHR.Modules.Attendance.Domain.Entities;
using AriaHR.Modules.Attendance.Application.Repositories;
using AriaHR.Modules.Attendance.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AriaHR.Modules.Attendance.Infrastructure.Repositories;

public class AttendanceReminderRepository : IAttendanceReminderRepository
{
    private readonly AttendanceDbContext _db;
    public AttendanceReminderRepository(AttendanceDbContext db) => _db = db ?? throw new ArgumentNullException(nameof(db));

    public async Task<AttendanceReminderPolicy?> GetPolicyAsync(Guid organizationId, bool tracking = false, CancellationToken cancellationToken = default)
    {
        var q = tracking ? _db.AttendanceReminderPolicies : _db.AttendanceReminderPolicies.AsNoTracking();
        return await q.FirstOrDefaultAsync(p => !p.IsDeleted && p.OrganizationId == organizationId, cancellationToken);
    }

    public async Task AddPolicyAsync(AttendanceReminderPolicy policy, CancellationToken cancellationToken = default)
    {
        await _db.AttendanceReminderPolicies.AddAsync(policy, cancellationToken);
    }

    public void UpdatePolicy(AttendanceReminderPolicy policy) => _db.AttendanceReminderPolicies.Update(policy);

    public async Task<bool> DispatchExistsAsync(string dedupeKey, CancellationToken cancellationToken = default)
        => await _db.AttendanceReminderDispatches.AnyAsync(d => !d.IsDeleted && d.DedupeKey == dedupeKey, cancellationToken);

    public async Task AddDispatchAsync(AttendanceReminderDispatch dispatch, CancellationToken cancellationToken = default)
        => await _db.AttendanceReminderDispatches.AddAsync(dispatch, cancellationToken);

    public async Task<IReadOnlyList<AttendanceReminderDispatch>> GetPendingDueAsync(DateTime nowUtc, int limit, CancellationToken cancellationToken = default)
        => await _db.AttendanceReminderDispatches
            .Where(d => !d.IsDeleted && d.DueAtUtc <= nowUtc &&
                        (d.Status == Domain.Enums.ReminderStatus.Pending ||
                         (d.Status == Domain.Enums.ReminderStatus.Processing &&
                          d.UpdatedAtUtc.HasValue &&
                          d.UpdatedAtUtc.Value <= nowUtc.AddMinutes(-5))))
            .OrderBy(d => d.DueAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<AttendanceReminderDispatch>> GetDispatchesForEmployeeDateAsync(Guid employeeId, DateOnly attendanceDate, CancellationToken cancellationToken = default)
        => await _db.AttendanceReminderDispatches
            .Where(d => !d.IsDeleted && d.EmployeeId == employeeId && d.AttendanceDate == attendanceDate)
            .ToListAsync(cancellationToken);

    public async Task<AttendanceReminderDispatch?> GetDispatchByIdAsync(Guid id, bool tracking = false, CancellationToken cancellationToken = default)
    {
        var q = tracking ? _db.AttendanceReminderDispatches : _db.AttendanceReminderDispatches.AsNoTracking();
        return await q.FirstOrDefaultAsync(d => !d.IsDeleted && d.Id == id, cancellationToken);
    }

    public bool TryClaimForDispatch(AttendanceReminderDispatch dispatch)
    {
        if (dispatch.Status != Domain.Enums.ReminderStatus.Pending &&
            !(dispatch.Status == Domain.Enums.ReminderStatus.Processing &&
              dispatch.UpdatedAtUtc.HasValue &&
              dispatch.UpdatedAtUtc.Value <= DateTime.UtcNow.AddMinutes(-5)))
        {
            return false;
        }

        dispatch.Status = Domain.Enums.ReminderStatus.Processing;
        dispatch.Attempts++;
        dispatch.UpdatedAtUtc = DateTime.UtcNow;
        return true;
    }

    public void UpdateDispatch(AttendanceReminderDispatch dispatch) => _db.AttendanceReminderDispatches.Update(dispatch);

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default) => await _db.SaveChangesAsync(cancellationToken);
}