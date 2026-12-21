using AriaHR.Modules.Identity.Domain.Entities;

namespace AriaHR.Modules.Identity.Application.Repositories;

public interface ITrustedDeviceHistoryRepository
{
    Task AddAsync(TrustedDeviceHistory history, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TrustedDeviceHistory>> GetByDeviceIdAsync(Guid trustedDeviceId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TrustedDeviceHistory>> GetByEmployeeAsync(Guid organizationId, Guid employeeId, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}