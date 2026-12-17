using AriaHR.Modules.Organization.Application.Repositories;
using AriaHR.Modules.Organization.Domain.Entities;
using AriaHR.Modules.Organization.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AriaHR.Modules.Organization.Infrastructure.Repositories;

/// <summary>
/// Implementation of IDeviceReplacementRequestRepository using Entity Framework Core.
/// </summary>
public class DeviceReplacementRequestRepository : IDeviceReplacementRequestRepository
{
    private readonly OrganizationDbContext _dbContext;

    public DeviceReplacementRequestRepository(OrganizationDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task<DeviceReplacementRequest?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.DeviceReplacementRequests
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<DeviceReplacementRequest>> GetPendingByCenterAsync(Guid centerId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.DeviceReplacementRequests
            .Where(x => x.OrganizationId == centerId && x.Status == DeviceReplacementRequest.DeviceReplacementRequestStatus.Pending)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<DeviceReplacementRequest?> GetPendingByEmployeeAsync(Guid employeeId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.DeviceReplacementRequests
            .FirstOrDefaultAsync(x => x.EmployeeId == employeeId && x.Status == DeviceReplacementRequest.DeviceReplacementRequestStatus.Pending, cancellationToken);
    }

    public async Task<IReadOnlyList<DeviceReplacementRequest>> GetHistoryByEmployeeAsync(Guid employeeId, Guid centerId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.DeviceReplacementRequests
            .Where(x => x.EmployeeId == employeeId && x.OrganizationId == centerId)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(DeviceReplacementRequest request, CancellationToken cancellationToken = default)
    {
        await _dbContext.DeviceReplacementRequests.AddAsync(request, cancellationToken);
    }

    public async Task UpdateAsync(DeviceReplacementRequest request, CancellationToken cancellationToken = default)
    {
        _dbContext.DeviceReplacementRequests.Update(request);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<DeviceReplacementRequest?> ApproveAsync(
        Guid requestId,
        string newDeviceId,
        Guid managerId,
        CancellationToken cancellationToken = default)
    {
        var supportsTransaction = _dbContext.Database.IsRelational();
        await using var transaction = supportsTransaction
            ? await _dbContext.Database.BeginTransactionAsync(cancellationToken)
            : null;

        try
        {
            var request = await _dbContext.DeviceReplacementRequests
                .FirstOrDefaultAsync(x => x.Id == requestId, cancellationToken);

            if (request == null)
            {
                return null;
            }

            if (request.Status != DeviceReplacementRequest.DeviceReplacementRequestStatus.Pending)
            {
                throw new InvalidOperationException("این درخواست قبلاً پردازش شده است و قابل تصویب نیست.");
            }

            var nowUtc = DateTime.UtcNow;

            // Revoke the old active trusted device (history row stays in the table).
            var activeDevice = await _dbContext.TrustedDevices
                .FirstOrDefaultAsync(x => x.EmployeeId == request.EmployeeId && x.RevokedAtUtc == null, cancellationToken);

            if (activeDevice == null)
            {
                throw new InvalidOperationException("برای این کارمند دستگاه ثبت‌شده فعالی وجود ندارد.");
            }

            activeDevice.RevokedAtUtc = nowUtc;

            // Activate the new trusted device.
            var newDevice = new TrustedDevice
            {
                Id = Guid.NewGuid(),
                EmployeeId = request.EmployeeId,
                DeviceId = newDeviceId,
                RegisteredAtUtc = nowUtc
            };

            await _dbContext.TrustedDevices.AddAsync(newDevice, cancellationToken);

            // Mark the request as Approved.
            request.Status = DeviceReplacementRequest.DeviceReplacementRequestStatus.Approved;
            request.NewDeviceId = newDeviceId;
            request.ApprovedByUserId = managerId;
            request.ApprovedAtUtc = nowUtc;

            await _dbContext.SaveChangesAsync(cancellationToken);

            if (transaction != null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            return request;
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