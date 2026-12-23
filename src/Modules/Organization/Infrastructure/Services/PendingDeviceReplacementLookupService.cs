using AriaHR.Modules.Organization.Domain.Entities;
using AriaHR.Modules.Organization.Infrastructure.Persistence;
using AriaHR.Shared.Services;
using Microsoft.EntityFrameworkCore;

namespace AriaHR.Modules.Organization.Infrastructure.Services;

public sealed class PendingDeviceReplacementLookupService : IPendingDeviceReplacementLookupService
{
    private readonly OrganizationDbContext _dbContext;

    public PendingDeviceReplacementLookupService(OrganizationDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public Task<bool> HasPendingReplacementAsync(
        Guid organizationId,
        Guid employeeId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.DeviceReplacementRequests
            .AsNoTracking()
            .AnyAsync(
                x => x.OrganizationId == organizationId
                    && x.EmployeeId == employeeId
                    && x.Status == DeviceReplacementRequest.DeviceReplacementRequestStatus.Pending,
                cancellationToken);
    }
}
