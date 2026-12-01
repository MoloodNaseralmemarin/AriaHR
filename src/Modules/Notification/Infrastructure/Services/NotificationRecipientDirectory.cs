using AriaHR.Modules.Identity.Infrastructure.Persistence;
using AriaHR.Modules.Notification.Application.Contracts;
using AriaHR.Modules.Organization.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AriaHR.Modules.Notification.Infrastructure.Services;

/// <summary>
/// Read-only view over Identity users and Organization centers.
/// The Notification module never writes another module's data; it only resolves
/// the selected centers into their active CenterManager recipients.
/// </summary>
public sealed class NotificationRecipientDirectory : INotificationRecipientDirectory
{
    private const string CenterManagerRoleName = "CenterManager";

    private readonly IdentityDbContext _identityDbContext;
    private readonly OrganizationDbContext _organizationDbContext;

    public NotificationRecipientDirectory(
        IdentityDbContext identityDbContext,
        OrganizationDbContext organizationDbContext)
    {
        _identityDbContext = identityDbContext ?? throw new ArgumentNullException(nameof(identityDbContext));
        _organizationDbContext = organizationDbContext ?? throw new ArgumentNullException(nameof(organizationDbContext));
    }

    public async Task<IReadOnlyDictionary<Guid, NotificationOrganizationInfo>> GetOrganizationsAsync(
        IReadOnlyCollection<Guid> organizationIds,
        CancellationToken cancellationToken = default)
    {
        var ids = organizationIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, NotificationOrganizationInfo>();
        }

        // The Organization query filter excludes soft-deleted centers, so a
        // deleted identifier simply does not resolve and is rejected upstream.
        var organizations = await _organizationDbContext.Organizations
            .AsNoTracking()
            .Where(o => ids.Contains(o.Id) && !o.IsDeleted)
            .Select(o => new { o.Id, o.Name, o.IsActive })
            .ToListAsync(cancellationToken);

        var managerIdsByOrganization = await _identityDbContext.Users
            .AsNoTracking()
            .Where(u => u.OrganizationId.HasValue
                        && ids.Contains(u.OrganizationId!.Value)
                        && u.IsActive
                        && !u.IsDeleted)
            .Where(u => _identityDbContext.UserRoles.Any(ur =>
                ur.UserId == u.Id
                && _identityDbContext.Roles.Any(r => r.Id == ur.RoleId && r.Name == CenterManagerRoleName)))
            .Select(u => new { u.Id, OrganizationId = u.OrganizationId!.Value })
            .ToListAsync(cancellationToken);

        var managersLookup = managerIdsByOrganization
            .GroupBy(u => u.OrganizationId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<Guid>)g.Select(u => u.Id).ToList());

        return organizations.ToDictionary(
            o => o.Id,
            o => new NotificationOrganizationInfo(
                o.Id,
                o.Name,
                o.IsActive,
                managersLookup.TryGetValue(o.Id, out var managers) ? managers : Array.Empty<Guid>()));
    }

    public async Task<IReadOnlyDictionary<Guid, NotificationRecipientProfile>> GetUserProfilesAsync(
        IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken = default)
    {
        var ids = userIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, NotificationRecipientProfile>();
        }

        var users = await _identityDbContext.Users
            .AsNoTracking()
            .Where(u => ids.Contains(u.Id) && !u.IsDeleted)
            .Select(u => new
            {
                u.Id,
                u.FirstName,
                u.LastName,
                u.OrganizationId,
                u.IsActive
            })
            .ToListAsync(cancellationToken);

        return users.ToDictionary(
            u => u.Id,
            u => new NotificationRecipientProfile(
                u.Id,
                BuildDisplayName(u.FirstName, u.LastName),
                u.OrganizationId,
                u.IsActive));
    }

    private static string BuildDisplayName(string? firstName, string? lastName)
    {
        var name = $"{firstName?.Trim()} {lastName?.Trim()}".Trim();
        return string.IsNullOrWhiteSpace(name) ? string.Empty : name;
    }
}
