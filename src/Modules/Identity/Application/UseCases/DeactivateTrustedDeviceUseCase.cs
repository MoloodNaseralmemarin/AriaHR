using AriaHR.Modules.Identity.Application.Repositories;
using AriaHR.Modules.Identity.Domain.Entities;

namespace AriaHR.Modules.Identity.Application.UseCases;

public class DeactivateTrustedDeviceUseCase
{
    private readonly ITrustedDeviceRepository _deviceRepository;
    private readonly ITrustedDeviceHistoryRepository _historyRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;

    public DeactivateTrustedDeviceUseCase(
        ITrustedDeviceRepository deviceRepository,
        ITrustedDeviceHistoryRepository historyRepository,
        IRefreshTokenRepository refreshTokenRepository)
    {
        _deviceRepository = deviceRepository ?? throw new ArgumentNullException(nameof(deviceRepository));
        _historyRepository = historyRepository ?? throw new ArgumentNullException(nameof(historyRepository));
        _refreshTokenRepository = refreshTokenRepository ?? throw new ArgumentNullException(nameof(refreshTokenRepository));
    }

    public async Task ExecuteAsync(
        Guid deviceId,
        Guid actorUserId,
        string? reason = null,
        CancellationToken cancellationToken = default)
    {
        var device = await _deviceRepository.GetByIdAsync(deviceId, cancellationToken);
        if (device == null)
        {
            throw new InvalidOperationException("دستگاه یافت نشد.");
        }

        string fromStatus = device.Status;
        device.Status = "Deactivated";
        device.DeactivatedAtUtc = DateTime.UtcNow;
        device.DeactivatedByUserId = actorUserId;
        device.DeactivationReason = reason;
        device.UpdatedAtUtc = DateTime.UtcNow;
        device.UpdatedByUserId = actorUserId;

        await _deviceRepository.UpdateAsync(device, cancellationToken);
        await _deviceRepository.SaveChangesAsync(cancellationToken);

        await _historyRepository.AddAsync(new TrustedDeviceHistory
        {
            Id = Guid.NewGuid(),
            TrustedDeviceId = device.Id,
            OrganizationId = device.OrganizationId,
            EmployeeId = device.EmployeeId,
            EventType = "Deactivated",
            FromStatus = fromStatus,
            ToStatus = "Deactivated",
            Reason = reason,
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = actorUserId
        }, cancellationToken);
        await _historyRepository.SaveChangesAsync(cancellationToken);

        await _refreshTokenRepository.RevokeAllDeviceTokensAsync(device.Id, cancellationToken);
    }
}