using AriaHR.Modules.Identity.Domain.Entities;

namespace AriaHR.Modules.Identity.Application.Repositories;

public interface IDeviceChallengeRepository
{
    Task<DeviceChallenge?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task AddAsync(DeviceChallenge challenge, CancellationToken cancellationToken = default);
    Task UpdateAsync(DeviceChallenge challenge, CancellationToken cancellationToken = default);

    /// <summary>Marks an unexpired, unused challenge as consumed. Returns false if it was already consumed or expired.</summary>
    Task<bool> ConsumeAsync(Guid challengeId, DateTime nowUtc, CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
