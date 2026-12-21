using AriaHR.Modules.Identity.Application.Repositories;
using AriaHR.Modules.Identity.Application.Services;
using AriaHR.Modules.Identity.Domain.Entities;

namespace AriaHR.Modules.Identity.Application.UseCases;

public class RegisterTrustedDeviceUseCase
{
    private readonly ITrustedDeviceRepository _deviceRepository;
    private readonly ITrustedDeviceHistoryRepository _historyRepository;
    private readonly IDeviceSignatureVerifier _signatureVerifier;

    public RegisterTrustedDeviceUseCase(
        ITrustedDeviceRepository deviceRepository,
        ITrustedDeviceHistoryRepository historyRepository,
        IDeviceSignatureVerifier signatureVerifier)
    {
        _deviceRepository = deviceRepository ?? throw new ArgumentNullException(nameof(deviceRepository));
        _historyRepository = historyRepository ?? throw new ArgumentNullException(nameof(historyRepository));
        _signatureVerifier = signatureVerifier ?? throw new ArgumentNullException(nameof(signatureVerifier));
    }

    /// <summary>
    /// Registers the current device as the employee's active binding. No manager approval is required;
    /// at most one active device per employee is enforced by the repository and database index.
    /// </summary>
    public async Task<TrustedDevice> ExecuteAsync(
        Guid userId,
        Guid employeeId,
        Guid organizationId,
        string deviceIdentifier,
        string platform,
        string publicKey,
        string keyAlgorithm,
        string? deviceName = null,
        CancellationToken cancellationToken = default)
    {
        if (!DeviceIdentifierHasher.IsValid(deviceIdentifier))
        {
            throw new ArgumentException("شناسه دستگاه نامعتبر است.");
        }

        string normalizedKey = publicKey?.Trim() ?? string.Empty;
        string normalizedAlgorithm = keyAlgorithm?.Trim().ToUpperInvariant() ?? string.Empty;
        if (normalizedKey.Length == 0 || normalizedKey.Length > 2048 ||
            !_signatureVerifier.IsValidPublicKey(normalizedKey, normalizedAlgorithm))
        {
            throw new ArgumentException("کلید عمومی یا الگوریتم دستگاه نامعتبر است.");
        }

        string platformValue = string.IsNullOrWhiteSpace(platform) ? "unknown" : platform.Trim();
        if (platformValue.Length > 20)
        {
            throw new ArgumentException("نام پلتفرم دستگاه نامعتبر است.");
        }

        string? deviceNameValue = string.IsNullOrWhiteSpace(deviceName) ? null : deviceName.Trim();
        if (deviceNameValue != null && deviceNameValue.Length > 100)
        {
            throw new ArgumentException("نام دستگاه نامعتبر است.");
        }

        var existing = await _deviceRepository.GetActiveByEmployeeAsync(organizationId, employeeId, cancellationToken);
        if (existing != null)
        {
            throw new InvalidOperationException("کاربر در حال حاضر یک دستگاه فعال دارد.");
        }

        string thumbprint = _signatureVerifier.ComputeThumbprint(normalizedKey);
        var existingByThumbprint = await _deviceRepository.GetByThumbprintAsync(thumbprint, cancellationToken);
        if (existingByThumbprint != null)
        {
            throw new InvalidOperationException("کلید عمومی دستگاه قبلاً ثبت شده است.");
        }

        DateTime nowUtc = DateTime.UtcNow;
        var device = new TrustedDevice
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            EmployeeId = employeeId,
            OrganizationId = organizationId,
            Platform = platformValue,
            PublicKey = normalizedKey,
            KeyAlgorithm = normalizedAlgorithm,
            PublicKeyThumbprint = thumbprint,
            DeviceIdentifierHash = DeviceIdentifierHasher.Hash(deviceIdentifier),
            DeviceName = deviceNameValue,
            Status = "Active",
            ActivatedAtUtc = nowUtc,
            ActivatedByUserId = userId,
            CreatedAtUtc = nowUtc,
            CreatedByUserId = userId
        };

        var history = new TrustedDeviceHistory
        {
            Id = Guid.NewGuid(),
            TrustedDeviceId = device.Id,
            TrustedDevice = device,
            OrganizationId = organizationId,
            EmployeeId = employeeId,
            EventType = "Registered",
            FromStatus = null,
            ToStatus = "Active",
            ActorRole = "Employee",
            CreatedAtUtc = nowUtc,
            CreatedByUserId = userId
        };

        await _deviceRepository.AddAsync(device, cancellationToken);
        await _historyRepository.AddAsync(history, cancellationToken);
        await _deviceRepository.SaveChangesAsync(cancellationToken);

        return device;
    }
}
