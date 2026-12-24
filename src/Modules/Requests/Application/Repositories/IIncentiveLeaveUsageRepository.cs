using AriaHR.Modules.Requests.Domain.Entities;
using AriaHR.Modules.Requests.Domain.Enums;

namespace AriaHR.Modules.Requests.Application.Repositories;

public interface IIncentiveLeaveUsageRepository
{
    Task AddAsync(IncentiveLeaveUsage usage, CancellationToken cancellationToken = default);
    Task<IncentiveLeaveUsage?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<IncentiveLeaveUsage>> GetByEmployeeIdAsync(Guid employeeId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<IncentiveLeaveUsage>> GetByEntitlementIdAsync(Guid entitlementId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<IncentiveLeaveUsage>> GetByOrganizationAsync(Guid organizationId, CancellationToken cancellationToken = default);

    Task<decimal> GetUsedAmountAsync(Guid entitlementId, DateOnly periodStart, DateOnly periodEnd, CancellationToken cancellationToken = default);
    Task<decimal> GetReservedAmountAsync(Guid entitlementId, DateOnly periodStart, DateOnly periodEnd, CancellationToken cancellationToken = default);
    Task<bool> HasIdempotencyKeyAsync(Guid entitlementId, string key, CancellationToken cancellationToken = default);

    Task UpdateAsync(IncentiveLeaveUsage usage, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);

    bool IsRelational();
    Task BeginTransactionAsync(CancellationToken cancellationToken = default);
    Task CommitTransactionAsync(CancellationToken cancellationToken = default);
    Task RollbackTransactionAsync(CancellationToken cancellationToken = default);
}