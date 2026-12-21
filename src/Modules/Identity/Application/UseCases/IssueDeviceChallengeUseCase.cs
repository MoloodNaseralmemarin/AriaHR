using AriaHR.Modules.Identity.Application.Repositories;
using AriaHR.Modules.Identity.Application.Services;
using AriaHR.Modules.Identity.Domain.Entities;
using System.Security.Cryptography;
using System.Text;

namespace AriaHR.Modules.Identity.Application.UseCases;

public class IssueDeviceChallengeUseCase
{
    public const string AttendancePurpose = "Attendance";
    public const string AttendanceBindingPurpose = "AttendanceBinding";

    private readonly IDeviceChallengeRepository _challengeRepository;
    private readonly ITrustedDeviceRepository _deviceRepository;
    private readonly IDeviceSignatureVerifier _signatureVerifier;

    public IssueDeviceChallengeUseCase(
        IDeviceChallengeRepository challengeRepository,
        ITrustedDeviceRepository deviceRepository,
        IDeviceSignatureVerifier signatureVerifier)
    {
        _challengeRepository = challengeRepository ?? throw new ArgumentNullException(nameof(challengeRepository));
        _deviceRepository = deviceRepository ?? throw new ArgumentNullException(nameof(deviceRepository));
        _signatureVerifier = signatureVerifier ?? throw new ArgumentNullException(nameof(signatureVerifier));
    }

    /// <summary>Legacy challenge endpoint bound to an existing trusted device id.</summary>
    public async Task<(Guid ChallengeId, string Nonce)> ExecuteAsync(
        Guid trustedDeviceId,
        Guid userId,
        Guid organizationId,
        string purpose = AttendancePurpose,
        int ttlSeconds = 60,
        CancellationToken cancellationToken = default)
    {
        var device = await _deviceRepository.GetByIdAsync(trustedDeviceId, cancellationToken);
        if (device == null)
        {
            throw new InvalidOperationException("دستگاه یافت نشد.");
        }

        var (challenge, nonce) = CreateChallenge(
            userId,
            organizationId,
            device.DeviceIdentifierHash,
            purpose,
            ttlSeconds);

        challenge.TrustedDeviceId = trustedDeviceId;

        await _challengeRepository.AddAsync(challenge, cancellationToken);
        await _challengeRepository.SaveChangesAsync(cancellationToken);

        return (challenge.Id, nonce);
    }

    /// <summary>
    /// Issues a single-use attendance challenge for a client device identifier.
    /// For a registered device the challenge is bound to that device ("Attendance").
    /// For any other device it is a pending binding challenge ("AttendanceBinding"); the device is
    /// only created later, inside the transaction of the first successful attendance operation.
    /// </summary>
    public async Task<(Guid ChallengeId, string Nonce)> IssueChallengeAsync(
        string deviceIdentifier,
        string? publicKey,
        string? keyAlgorithm,
        string? platform,
        string? deviceName,
        Guid userId,
        Guid employeeId,
        Guid organizationId,
        int ttlSeconds = 60,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty || employeeId == Guid.Empty || organizationId == Guid.Empty)
        {
            throw new ArgumentException("هویت کاربر یا کارمند نامعتبر است.");
        }

        if (!DeviceIdentifierHasher.IsValid(deviceIdentifier))
        {
            throw new ArgumentException("شناسه دستگاه نامعتبر است.");
        }

        string deviceIdentifierHash = DeviceIdentifierHasher.Hash(deviceIdentifier);
        var activeDevice = await _deviceRepository.GetActiveByEmployeeAsync(organizationId, employeeId, cancellationToken);

        var (challenge, nonce) = CreateChallenge(userId, organizationId, deviceIdentifierHash, AttendancePurpose, ttlSeconds);

        if (activeDevice != null &&
            !string.IsNullOrEmpty(activeDevice.DeviceIdentifierHash) &&
            string.Equals(activeDevice.DeviceIdentifierHash, deviceIdentifierHash, StringComparison.Ordinal))
        {
            // The device is already bound to this employee. If the client also sends key data, it must match.
            if (!string.IsNullOrWhiteSpace(publicKey) || !string.IsNullOrWhiteSpace(keyAlgorithm))
            {
                string presentedKey = publicKey?.Trim() ?? string.Empty;
                string presentedAlgorithm = keyAlgorithm?.Trim().ToUpperInvariant() ?? string.Empty;

                if (presentedKey.Length == 0 || presentedAlgorithm.Length == 0 ||
                    !_signatureVerifier.IsValidPublicKey(presentedKey, presentedAlgorithm) ||
                    !string.Equals(presentedAlgorithm, activeDevice.KeyAlgorithm, StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(_signatureVerifier.ComputeThumbprint(presentedKey), activeDevice.PublicKeyThumbprint, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException("کلید عمومی دستگاه با دستگاه ثبت‌شده مطابقت ندارد.");
                }
            }

            challenge.TrustedDeviceId = activeDevice.Id;
            challenge.Purpose = AttendancePurpose;
        }
        else
        {
            // Pending binding challenge. No device row is created here.
            if (string.IsNullOrWhiteSpace(publicKey) || string.IsNullOrWhiteSpace(keyAlgorithm))
            {
                throw new ArgumentException("برای ثبت دستگاه، کلید عمومی و الگوریتم کلید الزامی است.");
            }

            string registrationKey = publicKey.Trim();
            string registrationAlgorithm = keyAlgorithm.Trim().ToUpperInvariant();

            if (registrationKey.Length > 2048)
            {
                throw new ArgumentException("کلید عمومی دستگاه بیش از حد مجاز است.");
            }

            if (!_signatureVerifier.IsValidPublicKey(registrationKey, registrationAlgorithm))
            {
                throw new ArgumentException("کلید عمومی یا الگوریتم دستگاه نامعتبر است.");
            }

            string thumbprint = _signatureVerifier.ComputeThumbprint(registrationKey);
            var deviceWithSameKey = await _deviceRepository.GetByThumbprintAsync(thumbprint, cancellationToken);
            if (deviceWithSameKey != null &&
                (deviceWithSameKey.OrganizationId != organizationId ||
                 deviceWithSameKey.EmployeeId != employeeId ||
                 deviceWithSameKey.UserId != userId))
            {
                throw new InvalidOperationException("کلید عمومی دستگاه قبلاً به حساب دیگری متصل شده است.");
            }

            if (deviceWithSameKey != null &&
                !string.Equals(deviceWithSameKey.DeviceIdentifierHash, deviceIdentifierHash, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("کلید عمومی دستگاه قبلاً به دستگاه دیگری متصل شده است.");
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

            challenge.Purpose = AttendanceBindingPurpose;
            challenge.RegistrationPublicKey = registrationKey;
            challenge.RegistrationKeyAlgorithm = registrationAlgorithm;
            challenge.RegistrationPlatform = platformValue;
            challenge.RegistrationDeviceName = deviceNameValue;
        }

        await _challengeRepository.AddAsync(challenge, cancellationToken);
        await _challengeRepository.SaveChangesAsync(cancellationToken);

        return (challenge.Id, nonce);
    }

    private static (DeviceChallenge Challenge, string Nonce) CreateChallenge(
        Guid userId,
        Guid organizationId,
        string? deviceIdentifierHash,
        string purpose,
        int ttlSeconds)
    {
        byte[] nonceBytes = RandomNumberGenerator.GetBytes(16);
        string nonce = Convert.ToBase64String(nonceBytes);
        string nonceHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(nonce))).ToLowerInvariant();

        int effectiveTtl = ttlSeconds <= 0 ? 60 : Math.Clamp(ttlSeconds, 15, 300);
        DateTime nowUtc = DateTime.UtcNow;

        var challenge = new DeviceChallenge
        {
            Id = Guid.NewGuid(),
            OrganizationId = organizationId,
            UserId = userId,
            DeviceIdentifierHash = deviceIdentifierHash,
            NonceHash = nonceHash,
            Purpose = purpose,
            ExpiresAtUtc = nowUtc.AddSeconds(effectiveTtl),
            CreatedAtUtc = nowUtc,
            CreatedByUserId = userId
        };

        return (challenge, nonce);
    }
}
