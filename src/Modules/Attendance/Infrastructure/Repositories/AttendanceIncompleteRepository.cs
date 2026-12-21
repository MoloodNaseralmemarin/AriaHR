using AriaHR.Modules.Attendance.Domain.Entities;
using AriaHR.Modules.Attendance.Application.Repositories;
using AriaHR.Modules.Attendance.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AriaHR.Modules.Attendance.Infrastructure.Repositories;

public class AttendanceIncompleteRepository : IAttendanceIncompleteRepository
{
    private readonly AttendanceDbContext _db;
    public AttendanceIncompleteRepository(AttendanceDbContext db) => _db = db ?? throw new ArgumentNullException(nameof(db));

    public async Task<bool> FlagExistsAsync(string dedupeKey, CancellationToken cancellationToken = default)
        => await _db.AttendanceIncompleteFlags.AnyAsync(f => !f.IsDeleted && f.DedupeKey == dedupeKey, cancellationToken);

    public async Task AddFlagAsync(AttendanceIncompleteFlag flag, CancellationToken cancellationToken = default)
        => await _db.AttendanceIncompleteFlags.AddAsync(flag, cancellationToken);

    public async Task<IReadOnlyList<AttendanceIncompleteFlag>> GetFlagsForEmployeeAsync(Guid employeeId, CancellationToken cancellationToken = default)
        => await _db.AttendanceIncompleteFlags.AsNoTracking()
            .Where(f => !f.IsDeleted && f.EmployeeId == employeeId)
            .ToListAsync(cancellationToken);

    public async Task<(IReadOnlyList<AttendanceIncompleteFlag> Items, int TotalCount)> GetFlagsForScopeAsync(
        Guid? organizationId, Guid? employeeId, DateOnly? startDate, DateOnly? endDate,
        int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var q = _db.AttendanceIncompleteFlags.AsNoTracking().Where(f => !f.IsDeleted);
        if (organizationId.HasValue && organizationId.Value != Guid.Empty) q = q.Where(f => f.OrganizationId == organizationId.Value);
        if (employeeId.HasValue && employeeId.Value != Guid.Empty) q = q.Where(f => f.EmployeeId == employeeId.Value);
        if (startDate.HasValue) q = q.Where(f => f.AttendanceDate >= startDate.Value);
        if (endDate.HasValue) q = q.Where(f => f.AttendanceDate <= endDate.Value);
        var total = await q.CountAsync(cancellationToken);
        var items = await q.OrderByDescending(f => f.DetectedAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, total);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default) => await _db.SaveChangesAsync(cancellationToken);
}