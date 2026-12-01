using AriaHR.Modules.Organization.Application.DTOs;

namespace AriaHR.Modules.Organization.Application.Repositories;

public interface IOrganizationRepository
{
    Task<Domain.Entities.Organization?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Domain.Entities.Organization>> GetOrganizationsAsync(CancellationToken cancellationToken = default);
    Task AddAsync(Domain.Entities.Organization organization, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
    Task<int> CountAsync(CancellationToken cancellationToken = default);
    Task<(int TotalCount, int CreatedThisMonth)> GetDashboardSummaryAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Domain.Entities.Organization>> GetRecentOrganizationsAsync(int count, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RecentActivityDto>> GetRecentActivitiesAsync(int count, CancellationToken cancellationToken = default);
    Task<(int TotalCount, int ActiveCount, int AwaitingCompletionCount)> GetCentersOverviewAsync(CancellationToken cancellationToken = default);
    Task<PagedResult<RecentCenterDto>> GetRecentCentersPagedAsync(int page, int pageSize, CancellationToken cancellationToken = default);
    Task<PagedResult<RecentActivityDto>> GetRecentActivitiesPagedAsync(int page, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the identity fields of all non-deleted organizations except
    /// <paramref name="excludeId"/>. Used for normalized duplicate validation.
    /// </summary>
    Task<IReadOnlyList<OrganizationIdentitySnapshot>> GetIdentitySnapshotsAsync(
        Guid? excludeId = null,
        CancellationToken cancellationToken = default);
}

public sealed record OrganizationIdentitySnapshot(
    Guid Id,
    string Name,
    string Code,
    string? Phone);
