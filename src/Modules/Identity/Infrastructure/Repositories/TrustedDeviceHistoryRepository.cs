using AriaHR.Modules.Identity.Application.Repositories;
using AriaHR.Modules.Identity.Domain.Entities;
using AriaHR.Modules.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AriaHR.Modules.Identity.Infrastructure.Repositories;

public class TrustedDeviceHistoryRepository : ITrustedDeviceHistoryRepository
{
    private readonly IdentityDbContext _dbContext;

    public TrustedDeviceHistoryRepository(IdentityDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task AddAsync(TrustedDeviceHistory history, CancellationToken cancellationToken = default)
    {
        await _dbContext.TrustedDeviceHistories.AddAsync(history, cancellationToken);
    }

    public async Task<IReadOnlyList<TrustedDeviceHistory>> GetByDeviceIdAsync(Guid trustedDeviceId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.TrustedDeviceHistories
            .AsNoTracking()
            .Where(h => h.TrustedDeviceId == trustedDeviceId)
            .OrderByDescending(h => h.CreatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<TrustedDeviceHistory>> GetByEmployeeAsync(Guid organizationId, Guid employeeId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.TrustedDeviceHistories
            .AsNoTracking()
            .Where(h => h.OrganizationId == organizationId && h.EmployeeId == employeeId)
            .OrderByDescending(h => h.CreatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}