using AriaHR.Modules.Attendance.Domain.Entities;
using AriaHR.Modules.Attendance.Domain.Enums;
using AriaHR.Modules.Attendance.Application.Repositories;
using AriaHR.Modules.Attendance.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AriaHR.Modules.Attendance.Infrastructure.Repositories;

public class AttendanceCorrectionRepository : IAttendanceCorrectionRepository
{
    private readonly AttendanceDbContext _db;
    public AttendanceCorrectionRepository(AttendanceDbContext db) => _db = db ?? throw new ArgumentNullException(nameof(db));

    public async Task AddRequestAsync(AttendanceCorrectionRequest request, CancellationToken cancellationToken = default)
        => await _db.AttendanceCorrectionRequests.AddAsync(request, cancellationToken);

    public async Task<AttendanceCorrectionRequest?> GetRequestByIdAsync(Guid id, bool tracking = false, CancellationToken cancellationToken = default)
    {
        var q = tracking ? _db.AttendanceCorrectionRequests : _db.AttendanceCorrectionRequests.AsNoTracking();
        return await q.FirstOrDefaultAsync(r => !r.IsDeleted && r.Id == id, cancellationToken);
    }

    public async Task<bool> HasActiveConflictingRequestAsync(Guid employeeId, DateOnly attendanceDate, CorrectionType correctionType, CancellationToken cancellationToken = default)
        => await _db.AttendanceCorrectionRequests.AnyAsync(r => !r.IsDeleted && r.EmployeeId == employeeId && r.AttendanceDate == attendanceDate && r.CorrectionType == correctionType.ToString() && r.Status == CorrectionRequestStatus.Pending.ToString(), cancellationToken);

    public async Task<int> CountEmployeeRequestsForMonthAsync(Guid employeeId, int year, int month, CancellationToken cancellationToken = default)
        => await _db.AttendanceCorrectionRequests.CountAsync(r => !r.IsDeleted && r.EmployeeId == employeeId && r.SubmittedAtUtc.Year == year && r.SubmittedAtUtc.Month == month, cancellationToken);

    public async Task<IReadOnlyList<AttendanceCorrectionRequest>> GetEmployeeRequestsAsync(Guid employeeId, CancellationToken cancellationToken = default)
        => await _db.AttendanceCorrectionRequests.AsNoTracking().Where(r => !r.IsDeleted && r.EmployeeId == employeeId).ToListAsync(cancellationToken);

    public async Task<(IReadOnlyList<AttendanceCorrectionRequest> Items, int TotalCount)> GetRequestsForScopeAsync(
        Guid? organizationId, CorrectionRequestStatus? status, Guid? employeeId, DateOnly? startDate, DateOnly? endDate,
        int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var q = _db.AttendanceCorrectionRequests.AsNoTracking().Where(r => !r.IsDeleted);
        if (organizationId.HasValue && organizationId.Value != Guid.Empty) q = q.Where(r => r.OrganizationId == organizationId.Value);
        if (status.HasValue) q = q.Where(r => r.Status == status.Value.ToString());
        if (employeeId.HasValue && employeeId.Value != Guid.Empty) q = q.Where(r => r.EmployeeId == employeeId.Value);
        if (startDate.HasValue) q = q.Where(r => r.AttendanceDate >= startDate.Value);
        if (endDate.HasValue) q = q.Where(r => r.AttendanceDate <= endDate.Value);
        var total = await q.CountAsync(cancellationToken);
        var items = await q.OrderByDescending(r => r.SubmittedAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, total);
    }

    public async Task AddAuditAsync(AttendanceCorrectionAudit audit, CancellationToken cancellationToken = default)
        => await _db.AttendanceCorrectionAudits.AddAsync(audit, cancellationToken);

    public async Task<IReadOnlyList<AttendanceCorrectionAudit>> GetAuditsForRequestAsync(Guid requestId, CancellationToken cancellationToken = default)
        => await _db.AttendanceCorrectionAudits.AsNoTracking().Where(a => !a.IsDeleted && a.CorrectionRequestId == requestId).ToListAsync(cancellationToken);

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default) => await _db.SaveChangesAsync(cancellationToken);
}