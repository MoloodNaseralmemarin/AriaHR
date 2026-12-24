using AriaHR.Modules.Identity.Application.Repositories;
using AriaHR.Modules.Identity.Domain.Entities;
using AriaHR.Shared.Services;

namespace AriaHR.Modules.Identity.Application.UseCases;

public class ActivateTrustedDeviceUseCase
{
    private readonly ITrustedDeviceRepository _deviceRepository;
    private readonly ITrustedDeviceHistoryRepository _historyRepository;
    private readonly ICurrentUserService? _currentUserService;

    public ActivateTrustedDeviceUseCase(
        ITrustedDeviceRepository deviceRepository,
        ITrustedDeviceHistoryRepository historyRepository,
        ICurrentUserService? currentUserService = null)
    {
        _deviceRepository = deviceRepository ?? throw new ArgumentNullException(nameof(deviceRepository));
        _historyRepository = historyRepository ?? throw new ArgumentNullException(nameof(historyRepository));
        _currentUserService = currentUserService;
    }

    public Task ExecuteAsync(
        Guid deviceId,
        Guid actorUserId,
        CancellationToken cancellationToken = default)
    {
        return ExecuteAsync(deviceId, actorUserId, null, false, cancellationToken);
    }

    public async Task ExecuteAsync(
        Guid deviceId,
        Guid actorUserId,
        Guid? organizationId,
        CancellationToken cancellationToken = default)
    {
        await ExecuteAsync(deviceId, actorUserId, organizationId, false, cancellationToken);
    }

    public async Task ExecuteAsync(
        Guid deviceId,
        Guid actorUserId,
        Guid? organizationId,
        bool isSystemAdmin,
        CancellationToken cancellationToken = default)
    {
        var device = await _deviceRepository.GetByIdAsync(deviceId, cancellationToken);
        if (device == null)
        {
            throw new InvalidOperationException("دستگاه یافت نشد.");
        }

        EnsureOrganizationAccess(device, organizationId, isSystemAdmin);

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

    private void EnsureOrganizationAccess(AriaHR.Modules.Identity.Domain.Entities.TrustedDevice device, Guid? organizationId, bool isSystemAdmin)
    {
        Guid? resolvedOrg = organizationId;
        bool resolvedSystemAdmin = isSystemAdmin;

        if (_currentUserService != null)
        {
            if (!resolvedOrg.HasValue || resolvedOrg.Value == Guid.Empty)
            {
                resolvedOrg = _currentUserService.OrganizationId;
            }

            if (_currentUserService.IsInRole("SystemAdmin"))
            {
                resolvedSystemAdmin = true;
            }
        }

        if (resolvedSystemAdmin)
        {
            return;
        }

        if (resolvedOrg.HasValue && resolvedOrg.Value != Guid.Empty && device.OrganizationId != resolvedOrg.Value)
        {
            throw new UnauthorizedAccessException("شما دسترسی به این دستگاه را ندارید.");
        }
    }
}