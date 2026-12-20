using AriaHR.Modules.Identity.Infrastructure.Persistence;
using AriaHR.Shared.Contracts.Reporting;
using Microsoft.EntityFrameworkCore;

namespace AriaHR.Modules.Identity.Infrastructure.Services;

public sealed class IdentityUserReportingReadService : IIdentityUserReportingReadService
{
    private readonly IdentityDbContext _dbContext;

    public IdentityUserReportingReadService(IdentityDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task<IReadOnlyDictionary<Guid, IdentityUserDisplayNameData>> GetUserDisplayNamesByIdsAsync(
        IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken = default)
    {
        var result = new Dictionary<Guid, IdentityUserDisplayNameData>();

        if (userIds == null || userIds.Count == 0)
        {
            return result;
        }

        var distinctIds = userIds
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();

        if (distinctIds.Count == 0)
        {
            return result;
        }

        var users = await _dbContext.Users
            .AsNoTracking()
            .Where(u => distinctIds.Contains(u.Id) && !u.IsDeleted)
            .Select(u => new
            {
                u.Id,
                u.FirstName,
                u.LastName
            })
            .ToListAsync(cancellationToken);

        foreach (var user in users)
        {
            result[user.Id] = new IdentityUserDisplayNameData(
                user.Id,
                user.FirstName ?? string.Empty,
                user.LastName ?? string.Empty);
        }

        return result;
    }
}
