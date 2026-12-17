using AriaHR.Modules.Organization.Application.Repositories;
using AriaHR.Modules.Organization.Domain.Entities;
using AriaHR.Modules.Organization.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AriaHR.Modules.Organization.Infrastructure.Repositories;

/// <summary>
/// Implementation of ITrustedDeviceRepository using Entity Framework Core.
/// </summary>
public class TrustedDeviceRepository : ITrustedDeviceRepository
{
    private readonly OrganizationDbContext _dbContext;

    public TrustedDeviceRepository(OrganizationDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task<TrustedDevice?> GetActiveDeviceByEmployeeAsync(Guid employeeId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.TrustedDevices
            .FirstOrDefaultAsync(x => x.EmployeeId == employeeId && x.RevokedAtUtc == null, cancellationToken);
    }

    public async Task<TrustedDevice> AddAsync(TrustedDevice device, CancellationToken cancellationToken = default)
    {
        await _dbContext.TrustedDevices.AddAsync(device, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return device;
    }

    public async Task<TrustedDevice> UpdateAsync(TrustedDevice device, CancellationToken cancellationToken = default)
    {
        _dbContext.TrustedDevices.Update(device);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return device;
    }

    public async Task<TrustedDevice> ReplaceActiveDeviceAsync(Guid employeeId, string newDeviceId, CancellationToken cancellationToken = default)
    {
        var supportsTransaction = _dbContext.Database.IsRelational();
        await using var transaction = supportsTransaction
            ? await _dbContext.Database.BeginTransactionAsync(cancellationToken)
            : null;

        try
        {
            var activeDevice = await _dbContext.TrustedDevices
                .FirstOrDefaultAsync(x => x.EmployeeId == employeeId && x.RevokedAtUtc == null, cancellationToken);

            if (activeDevice == null)
            {
                throw new InvalidOperationException("برای این کارمند دستگاه ثبت‌شده فعالی وجود ندارد.");
            }

            var nowUtc = DateTime.UtcNow;
            activeDevice.RevokedAtUtc = nowUtc;

            var newDevice = new TrustedDevice
            {
                Id = Guid.NewGuid(),
                EmployeeId = employeeId,
                DeviceId = newDeviceId,
                RegisteredAtUtc = nowUtc
            };

            await _dbContext.TrustedDevices.AddAsync(newDevice, cancellationToken);
            await _dbContext.SaveChangesAsync(cancellationToken);

            if (transaction != null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            return newDevice;
        }
        catch
        {
            if (transaction != null)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            throw;
        }
    }
}