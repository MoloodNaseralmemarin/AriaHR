using AriaHR.Modules.Identity.Application.Repositories;
using AriaHR.Modules.Identity.Domain.Entities;
using AriaHR.Modules.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AriaHR.Modules.Identity.Infrastructure.Repositories;

public class DeviceChallengeRepository : IDeviceChallengeRepository
{
    private readonly IdentityDbContext _dbContext;

    public DeviceChallengeRepository(IdentityDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task<DeviceChallenge?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.DeviceChallenges
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
    }

    public async Task AddAsync(DeviceChallenge challenge, CancellationToken cancellationToken = default)
    {
        await _dbContext.DeviceChallenges.AddAsync(challenge, cancellationToken);
    }

    public async Task UpdateAsync(DeviceChallenge challenge, CancellationToken cancellationToken = default)
    {
        _dbContext.DeviceChallenges.Update(challenge);
        await Task.CompletedTask;
    }

    public async Task<bool> ConsumeAsync(Guid challengeId, DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        if (_dbContext.Database.IsRelational())
        {
            // Single conditional UPDATE so two requests cannot consume the same challenge.
            int updated = await _dbContext.DeviceChallenges
                .Where(c => c.Id == challengeId && c.ConsumedAtUtc == null && c.ExpiresAtUtc > nowUtc)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(c => c.ConsumedAtUtc, nowUtc)
                    .SetProperty(c => c.UpdatedAtUtc, nowUtc), cancellationToken);

            return updated == 1;
        }

        var challenge = await _dbContext.DeviceChallenges
            .FirstOrDefaultAsync(c => c.Id == challengeId, cancellationToken);

        if (challenge == null || challenge.ConsumedAtUtc != null || challenge.ExpiresAtUtc <= nowUtc)
        {
            return false;
        }

        challenge.ConsumedAtUtc = nowUtc;
        challenge.UpdatedAtUtc = nowUtc;
        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
