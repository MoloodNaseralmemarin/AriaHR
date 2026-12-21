using AriaHR.Modules.Attendance.Application.Repositories;
using AriaHR.Modules.Attendance.Domain.Entities;
using AriaHR.Modules.Attendance.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AriaHR.Modules.Attendance.Infrastructure.Repositories;

public class AttendanceCorrectionRequestRepository : IAttendanceCorrectionRequestRepository
{
    private readonly AttendanceDbContext _db;
    public AttendanceCorrectionRequestRepository(AttendanceDbContext db) => _db = db;

    public async Task<AttendanceCorrectionRequest?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await _db.AttendanceCorrectionRequests.FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task<IReadOnlyList<AttendanceCorrectionRequest>> GetByEmployeeIdAsync(Guid employeeId, CancellationToken ct = default)
        => await _db.AttendanceCorrectionRequests.Where(x => x.EmployeeId == employeeId).OrderByDescending(x => x.SubmittedAtUtc).ToListAsync(ct);

    public async Task<IReadOnlyList<AttendanceCorrectionRequest>> GetPendingByScopeAsync(Guid organizationId, Guid? centerId, CancellationToken ct = default)
    {
        var q = _db.AttendanceCorrectionRequests.Where(x => x.OrganizationId == organizationId && x.Status == "Pending");
        if (centerId.HasValue && centerId.Value != Guid.Empty)
            q = q.Where(x => x.CenterId == centerId.Value);
        return await q.OrderBy(x => x.SubmittedAtUtc).ToListAsync(ct);
    }

    public async Task<bool> HasPendingForEmployeeAndDateAsync(Guid employeeId, DateOnly date, CancellationToken ct = default)
        => await _db.AttendanceCorrectionRequests.AnyAsync(x => x.EmployeeId == employeeId && x.AttendanceDate == date && x.Status == "Pending", ct);

    public async Task<int> CountByEmployeeInMonthAsync(Guid employeeId, int year, int month, CancellationToken ct = default)
    {
        // AttendanceDate is DateOnly; filter by year/month via components.
        return await _db.AttendanceCorrectionRequests.CountAsync(x => x.EmployeeId == employeeId
            && x.AttendanceDate.Year == year && x.AttendanceDate.Month == month, ct);
    }

    public async Task AddAsync(AttendanceCorrectionRequest entity, CancellationToken ct = default)
    {
        await _db.AttendanceCorrectionRequests.AddAsync(entity, ct);
        await _db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(AttendanceCorrectionRequest entity, CancellationToken ct = default)
    {
        _db.AttendanceCorrectionRequests.Update(entity);
        await _db.SaveChangesAsync(ct);
    }

    public async Task SaveChangesAsync(CancellationToken ct = default) => await _db.SaveChangesAsync(ct);
}