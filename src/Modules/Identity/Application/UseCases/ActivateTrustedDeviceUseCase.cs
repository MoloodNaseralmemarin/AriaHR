using AriaHR.Modules.Identity.Application.Repositories;
using AriaHR.Modules.Identity.Domain.Entities;

namespace AriaHR.Modules.Identity.Application.UseCases;

public class ActivateTrustedDeviceUseCase
{
    private readonly ITrustedDeviceRepository _deviceRepository;
    private readonly ITrustedDeviceHistoryRepository _historyRepository;

    public ActivateTrustedDeviceUseCase(
        ITrustedDeviceRepository deviceRepository,
        ITrustedDeviceHistoryRepository historyRepository)
    {
        _deviceRepository = deviceRepository ?? throw new ArgumentNullException(nameof(deviceRepository));
        _historyRepository = historyRepository ?? throw new ArgumentNullException(nameof(historyRepository));
    }

    public async Task ExecuteAsync(
        Guid deviceId,
        Guid actorUserId,
        CancellationToken cancellationToken = default)
    {
        var device = await _deviceRepository.GetByIdAsync(deviceId, cancellationToken);
        if (device == null)
        {
            throw new InvalidOperationException("دستگاه یافت نشد.");
        }

        string fromStatus = device.Status;
        device.Status = "Active";
        device.ActivatedAtUtc = DateTime.UtcNow;
        device.ActivatedByUserId = actorUserId;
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
            EventType = "Activated",
            FromStatus = fromStatus,
            ToStatus = "Active",
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = actorUserId
        }, cancellationToken);
        await _historyRepository.SaveChangesAsync(cancellationToken);
    }
}