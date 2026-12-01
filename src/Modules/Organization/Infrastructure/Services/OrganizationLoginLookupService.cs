using AriaHR.Modules.Identity.Infrastructure.Persistence;
using AriaHR.Modules.Organization.Application.Services;
using Microsoft.EntityFrameworkCore;

namespace AriaHR.Modules.Organization.Infrastructure.Services;

public class OrganizationLoginLookupService : IOrganizationLoginLookupService
{
    private readonly IdentityDbContext _identityDbContext;

    public OrganizationLoginLookupService(IdentityDbContext identityDbContext)
    {
        _identityDbContext = identityDbContext ?? throw new ArgumentNullException(nameof(identityDbContext));
    }

    public async Task<IReadOnlyDictionary<string, ManagerLoginState>> GetManagerLoginStatesAsync(
        IEnumerable<string> phoneNumbers,
        CancellationToken cancellationToken = default)
    {
        var phones = phoneNumbers
            .Where(phone => !string.IsNullOrWhiteSpace(phone))
            .Select(phone => phone.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (phones.Count == 0)
        {
            return new Dictionary<string, ManagerLoginState>(StringComparer.Ordinal);
        }

        var users = await _identityDbContext.Users
            .AsNoTracking()
            .Where(user => !user.IsDeleted && phones.Contains(user.PhoneNumber))
            .Select(user => new
            {
                user.Id,
                user.PhoneNumber,
                user.OrganizationId,
                user.IsActive
            })
            .ToListAsync(cancellationToken);

        if (users.Count == 0)
        {
            return new Dictionary<string, ManagerLoginState>(StringComparer.Ordinal);
        }

        var userIds = users.Select(user => user.Id).ToList();

        var managerRoleId = await _identityDbContext.Roles
            .AsNoTracking()
            .Where(role => role.Name == "CenterManager")
            .Select(role => role.Id)
            .FirstOrDefaultAsync(cancellationToken);

        var managerUserIds = managerRoleId == Guid.Empty
            ? new HashSet<Guid>()
            : (await _identityDbContext.UserRoles
                .AsNoTracking()
                .Where(userRole => userIds.Contains(userRole.UserId) && userRole.RoleId == managerRoleId)
                .Select(userRole => userRole.UserId)
                .ToListAsync(cancellationToken))
                .ToHashSet();

        var result = new Dictionary<string, ManagerLoginState>(StringComparer.Ordinal);
        foreach (var user in users)
        {
            result[user.PhoneNumber] = new ManagerLoginState(
                user.Id,
                user.OrganizationId,
                user.IsActive,
                managerUserIds.Contains(user.Id));
        }

        return result;
    }
}
