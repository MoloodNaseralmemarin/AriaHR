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
}