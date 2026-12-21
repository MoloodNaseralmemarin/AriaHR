using AriaHR.Modules.Attendance.Domain.Entities;
using AriaHR.Modules.Attendance.Application.Repositories;
using AriaHR.Modules.Attendance.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AriaHR.Modules.Attendance.Infrastructure.Repositories;

public class CenterSmsPolicyRepository : ICenterSmsPolicyRepository
{
    private readonly AttendanceDbContext _db;
    public CenterSmsPolicyRepository(AttendanceDbContext db) => _db = db ?? throw new ArgumentNullException(nameof(db));

    public async Task<CenterSmsPolicy?> GetByCenterAsync(Guid organizationId, Guid centerId, CancellationToken cancellationToken = default)
        => await _db.Set<CenterSmsPolicy>().AsNoTracking()
            .FirstOrDefaultAsync(p => !p.IsDeleted && p.OrganizationId == organizationId && p.CenterId == centerId, cancellationToken);

    public async Task AddAsync(CenterSmsPolicy policy, CancellationToken cancellationToken = default)
        => await _db.Set<CenterSmsPolicy>().AddAsync(policy, cancellationToken);

    public void Update(CenterSmsPolicy policy) => _db.Set<CenterSmsPolicy>().Update(policy);

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default) => await _db.SaveChangesAsync(cancellationToken);
}