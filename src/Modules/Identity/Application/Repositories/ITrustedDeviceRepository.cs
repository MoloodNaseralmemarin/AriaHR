using AriaHR.Modules.Identity.Domain.Entities;

namespace AriaHR.Modules.Identity.Application.Repositories;

public interface ITrustedDeviceRepository
{
    Task<TrustedDevice?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<TrustedDevice?> GetActiveByEmployeeAsync(Guid organizationId, Guid employeeId, CancellationToken cancellationToken = default);
    Task<TrustedDevice?> GetByThumbprintAsync(string publicKeyThumbprint, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TrustedDevice>> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TrustedDevice>> GetByEmployeeAsync(Guid organizationId, Guid employeeId, CancellationToken cancellationToken = default);
    Task AddAsync(TrustedDevice device, CancellationToken cancellationToken = default);
    Task UpdateAsync(TrustedDevice device, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>Clears tracked changes after a failed save so the entity can be re-read cleanly.</summary>
    void ClearChanges();
}
