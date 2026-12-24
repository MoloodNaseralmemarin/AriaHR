using AriaHR.Modules.Identity.Application.Repositories;
using AriaHR.Modules.Identity.Domain.Entities;
using AriaHR.Shared.Services;

namespace AriaHR.Modules.Identity.Application.UseCases;

public class DeactivateTrustedDeviceUseCase
{
    private readonly ITrustedDeviceRepository _deviceRepository;
    private readonly ITrustedDeviceHistoryRepository _historyRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly ICurrentUserService? _currentUserService;

    public DeactivateTrustedDeviceUseCase(
        ITrustedDeviceRepository deviceRepository,
        ITrustedDeviceHistoryRepository historyRepository,
        IRefreshTokenRepository refreshTokenRepository,
        ICurrentUserService? currentUserService = null)
    {
        _deviceRepository = deviceRepository ?? throw new ArgumentNullException(nameof(deviceRepository));
        _historyRepository = historyRepository ?? throw new ArgumentNullException(nameof(historyRepository));
        _refreshTokenRepository = refreshTokenRepository ?? throw new ArgumentNullException(nameof(refreshTokenRepository));
        _currentUserService = currentUserService;
    }

    public Task ExecuteAsync(
        Guid deviceId,
        Guid actorUserId,
        string? reason = null,
        CancellationToken cancellationToken = default)
    {
        return ExecuteAsync(deviceId, actorUserId, reason, null, false, cancellationToken);
    }

    public Task ExecuteAsync(
        Guid deviceId,
        Guid actorUserId,
        string? reason,
        Guid? organizationId,
        CancellationToken cancellationToken = default)
    {
        return ExecuteAsync(deviceId, actorUserId, reason, organizationId, false, cancellationToken);
    }

    public async Task ExecuteAsync(
        Guid deviceId,
        Guid actorUserId,
        string? reason,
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