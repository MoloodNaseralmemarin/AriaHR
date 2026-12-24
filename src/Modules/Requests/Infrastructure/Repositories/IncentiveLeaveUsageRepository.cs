using AriaHR.Modules.Requests.Application.Repositories;
using AriaHR.Modules.Requests.Domain.Entities;
using AriaHR.Modules.Requests.Domain.Enums;
using AriaHR.Modules.Requests.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AriaHR.Modules.Requests.Infrastructure.Repositories;

public class IncentiveLeaveUsageRepository : IIncentiveLeaveUsageRepository
{
    private readonly RequestsDbContext _dbContext;

    public IncentiveLeaveUsageRepository(RequestsDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task AddAsync(IncentiveLeaveUsage usage, CancellationToken cancellationToken = default)
    {
        await _dbContext.IncentiveLeaveUsages.AddAsync(usage, cancellationToken);
    }

    public async Task<IncentiveLeaveUsage?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.IncentiveLeaveUsages
            .FirstOrDefaultAsync(u => u.Id == id && !u.IsDeleted, cancellationToken);
    }

    public async Task<IReadOnlyList<IncentiveLeaveUsage>> GetByEmployeeIdAsync(Guid employeeId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.IncentiveLeaveUsages
            .AsNoTracking()
            .Where(u => u.EmployeeId == employeeId && !u.IsDeleted)
            .OrderByDescending(u => u.CreatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<IncentiveLeaveUsage>> GetByEntitlementIdAsync(Guid entitlementId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.IncentiveLeaveUsages
            .AsNoTracking()
            .Where(u => u.EntitlementId == entitlementId && !u.IsDeleted)
            .OrderByDescending(u => u.CreatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<IncentiveLeaveUsage>> GetByOrganizationAsync(Guid organizationId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.IncentiveLeaveUsages
            .AsNoTracking()
            .Where(u => u.OrganizationId == organizationId && !u.IsDeleted)
            .OrderByDescending(u => u.CreatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<decimal> GetUsedAmountAsync(Guid entitlementId, DateOnly periodStart, DateOnly periodEnd, CancellationToken cancellationToken = default)
    {
        return await _dbContext.IncentiveLeaveUsages
            .AsNoTracking()
            .Where(u => u.EntitlementId == entitlementId && !u.IsDeleted && u.Status == RequestStatus.Approved && u.Date >= periodStart && u.Date <= periodEnd)
            .SumAsync(u => (decimal?)u.Amount, cancellationToken) ?? 0m;
    }

    public async Task<decimal> GetReservedAmountAsync(Guid entitlementId, DateOnly periodStart, DateOnly periodEnd, CancellationToken cancellationToken = default)
    {
        return await _dbContext.IncentiveLeaveUsages
            .AsNoTracking()
            .Where(u => u.EntitlementId == entitlementId &&
                        !u.IsDeleted &&
                        (u.Status == RequestStatus.Approved || u.Status == RequestStatus.Pending) &&
                        u.Date >= periodStart &&
                        u.Date <= periodEnd)
            .SumAsync(u => (decimal?)u.Amount, cancellationToken) ?? 0m;
    }

    public async Task<bool> HasIdempotencyKeyAsync(Guid entitlementId, string key, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(key)) return false;
        return await _dbContext.IncentiveLeaveUsages
            .AsNoTracking()
            .AnyAsync(u => u.EntitlementId == entitlementId && u.IdempotencyKey == key && !u.IsDeleted, cancellationToken);
    }

    public Task UpdateAsync(IncentiveLeaveUsage usage, CancellationToken cancellationToken = default)
    {
        _dbContext.IncentiveLeaveUsages.Update(usage);
        return Task.CompletedTask;
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public bool IsRelational() => _dbContext.Database.IsRelational();

    public async Task BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_dbContext.Database.IsRelational() && _dbContext.Database.CurrentTransaction == null)
        {
            await _dbContext.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        }
    }

    public async Task CommitTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_dbContext.Database.CurrentTransaction != null)
        {
            await _dbContext.Database.CommitTransactionAsync(cancellationToken);
        }
    }

    public async Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_dbContext.Database.CurrentTransaction != null)
        {
            await _dbContext.Database.RollbackTransactionAsync(cancellationToken);
        }
    }
}