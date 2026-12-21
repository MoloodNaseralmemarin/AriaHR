using AriaHR.Modules.Identity.Application.Repositories;
using AriaHR.Modules.Identity.Domain.Entities;
using AriaHR.Modules.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AriaHR.Modules.Identity.Infrastructure.Repositories;

public class TrustedDeviceRepository : ITrustedDeviceRepository
{
    private readonly IdentityDbContext _dbContext;

    public TrustedDeviceRepository(IdentityDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task<TrustedDevice?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.TrustedDevices
            .FirstOrDefaultAsync(d => !d.IsDeleted && d.Id == id, cancellationToken);
    }

    public async Task<TrustedDevice?> GetActiveByEmployeeAsync(Guid organizationId, Guid employeeId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.TrustedDevices
            .FirstOrDefaultAsync(d => !d.IsDeleted && d.OrganizationId == organizationId && d.EmployeeId == employeeId && d.Status == "Active", cancellationToken);
    }

    public async Task<TrustedDevice?> GetByThumbprintAsync(string publicKeyThumbprint, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(publicKeyThumbprint))
        {
            return null;
        }
        return await _dbContext.TrustedDevices
            .FirstOrDefaultAsync(d => !d.IsDeleted && d.PublicKeyThumbprint == publicKeyThumbprint && d.Status == "Active", cancellationToken);
    }

    public async Task<IReadOnlyList<TrustedDevice>> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.TrustedDevices
            .AsNoTracking()
            .Where(d => !d.IsDeleted && d.UserId == userId)
            .OrderByDescending(d => d.CreatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<TrustedDevice>> GetByEmployeeAsync(Guid organizationId, Guid employeeId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.TrustedDevices
            .AsNoTracking()
            .Where(d => !d.IsDeleted && d.OrganizationId == organizationId && d.EmployeeId == employeeId)
            .OrderByDescending(d => d.CreatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(TrustedDevice device, CancellationToken cancellationToken = default)
    {
        await _dbContext.TrustedDevices.AddAsync(device, cancellationToken);
    }

    public async Task UpdateAsync(TrustedDevice device, CancellationToken cancellationToken = default)
    {
        _dbContext.TrustedDevices.Update(device);
        await Task.CompletedTask;
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public void ClearChanges()
    {
        _dbContext.ChangeTracker.Clear();
    }
}