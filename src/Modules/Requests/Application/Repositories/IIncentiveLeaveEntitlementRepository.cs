using AriaHR.Modules.Requests.Domain.Entities;

namespace AriaHR.Modules.Requests.Application.Repositories;

public interface IIncentiveLeaveEntitlementRepository
{
    Task AddAsync(IncentiveLeaveEntitlement entitlement, CancellationToken cancellationToken = default);
    Task<IncentiveLeaveEntitlement?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<IncentiveLeaveEntitlement>> GetByEmployeeIdAsync(Guid employeeId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<IncentiveLeaveEntitlement>> GetByOrganizationAsync(Guid organizationId, CancellationToken cancellationToken = default);
    Task UpdateAsync(IncentiveLeaveEntitlement entitlement, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);

    bool IsRelational();
    Task BeginTransactionAsync(CancellationToken cancellationToken = default);
    Task CommitTransactionAsync(CancellationToken cancellationToken = default);
    Task RollbackTransactionAsync(CancellationToken cancellationToken = default);
}