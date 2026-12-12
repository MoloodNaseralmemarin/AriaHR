using AriaHR.Modules.Organization.Domain.Entities;

namespace AriaHR.Modules.Organization.Application.Repositories;

public interface IBranchRepository
{
    Task<Branch?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Branch>> GetByOrganizationIdAsync(Guid organizationId, CancellationToken cancellationToken = default);
    Task AddAsync(Branch branch, CancellationToken cancellationToken = default);
    Task UpdateAsync(Branch branch, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the identity fields of the centers of one organization except
    /// <paramref name="excludeId"/>. Used for normalized duplicate validation.
    /// </summary>
    Task<IReadOnlyList<CenterIdentitySnapshot>> GetIdentitySnapshotsAsync(
        Guid organizationId,
        Guid? excludeId = null,
        CancellationToken cancellationToken = default);
}

public sealed record CenterIdentitySnapshot(
    Guid Id,
    string Name,
    string Code,
    string? Phone,
    string? Email);
