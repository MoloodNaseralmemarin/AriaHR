using AriaHR.Modules.Identity.Application.Repositories;
using AriaHR.Modules.Identity.Application.Services;
using AriaHR.Modules.Identity.Application.UseCases;
using AriaHR.Modules.Identity.Domain.Entities;
using AriaHR.Shared.Services;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace AriaHR.Modules.Identity.Infrastructure.Services;

public class TrustedDeviceLookupService : ITrustedDeviceLookupService
{
    public const string CheckInAction = "CheckIn";
    public const string CheckOutAction = "CheckOut";

    private const string DeviceRequiredMessage = "اطلاعات دستگاه (شناسه دستگاه، چالش و امضا) ناقص است.";
    private const string ChallengeInvalidMessage = "چالش نامعتبر یا منقضی است.";
    private const string ChallengeConsumedMessage = "چالش قبلاً مصرف شده است.";
    private const string SignatureInvalidMessage = "امضای دستگاه نامعتبر است.";
    private const string DeviceAlreadyBoundMessage =
        "این حساب کاربری به دستگاه دیگری متصل است. برای ثبت تردد، لطفاً از دستگاه ثبت‌شده خود استفاده کنید.";
    private const string CheckoutDifferentDeviceMessage =
        "برای ثبت خروج، باید از همان دستگاهی استفاده کنید که ورود خود را با آن ثبت کرده‌اید.";

    private readonly ITrustedDeviceRepository _deviceRepository;
    private readonly ITrustedDeviceHistoryRepository _historyRepository;
    private readonly IDeviceChallengeRepository _challengeRepository;
    private readonly IDeviceSignatureVerifier _signatureVerifier;

    public TrustedDeviceLookupService(
        ITrustedDeviceRepository deviceRepository,
        ITrustedDeviceHistoryRepository historyRepository,
        IDeviceChallengeRepository challengeRepository,
        IDeviceSignatureVerifier signatureVerifier)
    {
        _deviceRepository = deviceRepository ?? throw new ArgumentNullException(nameof(deviceRepository));
        _historyRepository = historyRepository ?? throw new ArgumentNullException(nameof(historyRepository));
        _challengeRepository = challengeRepository ?? throw new ArgumentNullException(nameof(challengeRepository));
        _signatureVerifier = signatureVerifier ?? throw new ArgumentNullException(nameof(signatureVerifier));
    }

    public async Task<TrustedDeviceAuthResult> VerifyAttendanceDeviceAsync(
        Guid userId,
        Guid employeeId,
        Guid organizationId,
        string deviceIdentifier,
        Guid challengeId,
        string signature,
        string attendanceAction,
        Guid? openAttendanceTrustedDeviceId,
        CancellationToken cancellationToken = default)
    {
        if (!DeviceIdentifierHasher.IsValid(deviceIdentifier) ||
            challengeId == Guid.Empty ||
            string.IsNullOrWhiteSpace(signature))
        {
            return Invalid("DEVICE_REQUIRED", DeviceRequiredMessage, 400);
        }

        DateTime nowUtc = DateTime.UtcNow;
        string deviceIdentifierHash = DeviceIdentifierHasher.Hash(deviceIdentifier);

        var activeDevice = await _deviceRepository.GetActiveByEmployeeAsync(organizationId, employeeId, cancellationToken);

        // A device that was revoked or replaced must never be silently re-registered through the
        // attendance binding flow. Replacement requires explicit manager approval.
        if (activeDevice == null)
        {
            var existingDevices = await _deviceRepository.GetByEmployeeAsync(organizationId, employeeId, cancellationToken);
            if (existingDevices.Count > 0)
            {
                return Invalid("DEVICE_REVOKED", "دستگاه معتمد قبلی باطل یا جایگزین شده است. برای استفاده از دستگاه جدید، درخواست جایگزینی را ثبت و تایید مدیر مرکز را دریافت کنید.", 403);
            }
        }

        var challenge = await _challengeRepository.GetByIdAsync(challengeId, cancellationToken);

        if (challenge == null ||
            challenge.UserId != userId ||
            challenge.OrganizationId != organizationId ||
            challenge.ConsumedAtUtc != null ||
            challenge.ExpiresAtUtc <= nowUtc ||
            string.IsNullOrEmpty(challenge.DeviceIdentifierHash) ||
            !string.Equals(challenge.DeviceIdentifierHash, deviceIdentifierHash, StringComparison.Ordinal))
        {
            return Invalid("CHALLENGE_INVALID", ChallengeInvalidMessage, 403);
        }

        string signedPayload = challengeId.ToString("D");

        if (activeDevice != null &&
            !string.IsNullOrEmpty(activeDevice.DeviceIdentifierHash) &&
            string.Equals(activeDevice.DeviceIdentifierHash, deviceIdentifierHash, StringComparison.Ordinal))
        {
            if (challenge.Purpose != IssueDeviceChallengeUseCase.AttendancePurpose ||
                challenge.TrustedDeviceId != activeDevice.Id)
            {
                return Invalid("CHALLENGE_INVALID", ChallengeInvalidMessage, 403);
            }

            if (!_signatureVerifier.Verify(activeDevice.PublicKey, activeDevice.KeyAlgorithm, signedPayload, signature))
            {
                return Invalid("DEVICE_SIGNATURE_INVALID", SignatureInvalidMessage, 403);
            }

            if (!await _challengeRepository.ConsumeAsync(challengeId, nowUtc, cancellationToken))
            {
                return Invalid("CHALLENGE_INVALID", ChallengeConsumedMessage, 403);
            }

            activeDevice.LastSeenAtUtc = nowUtc;
            await _deviceRepository.UpdateAsync(activeDevice, cancellationToken);
            await _deviceRepository.SaveChangesAsync(cancellationToken);

            return new TrustedDeviceAuthResult(true, TrustedDeviceId: activeDevice.Id);
        }

        // Either the employee has no active device yet, or the request comes from a different device.
        if (challenge.Purpose != IssueDeviceChallengeUseCase.AttendanceBindingPurpose ||
            challenge.TrustedDeviceId != null ||
            string.IsNullOrWhiteSpace(challenge.RegistrationPublicKey) ||
            string.IsNullOrWhiteSpace(challenge.RegistrationKeyAlgorithm))
        {
            return Invalid("CHALLENGE_INVALID", ChallengeInvalidMessage, 403);
        }

        if (!_signatureVerifier.Verify(
                challenge.RegistrationPublicKey,
                challenge.RegistrationKeyAlgorithm,
                signedPayload,
                signature))
        {
            return Invalid("DEVICE_SIGNATURE_INVALID", SignatureInvalidMessage, 403);
        }

        if (!await _challengeRepository.ConsumeAsync(challengeId, nowUtc, cancellationToken))
        {
            return Invalid("CHALLENGE_INVALID", ChallengeConsumedMessage, 403);
        }

        if (activeDevice != null)
        {
            bool isCheckoutFromBoundSession =
                string.Equals(attendanceAction, CheckOutAction, StringComparison.Ordinal) &&
                openAttendanceTrustedDeviceId.HasValue;

            return isCheckoutFromBoundSession
                ? Invalid("DEVICE_MISMATCH", CheckoutDifferentDeviceMessage, 403)
                : Invalid("DEVICE_ALREADY_BOUND", DeviceAlreadyBoundMessage, 403);
        }

        if (string.Equals(attendanceAction, CheckOutAction, StringComparison.Ordinal) &&
            openAttendanceTrustedDeviceId.HasValue)
        {
            // The open session was bound to a device that is no longer the active one. Do not allow
            // another device to close it.
            return Invalid("DEVICE_MISMATCH", CheckoutDifferentDeviceMessage, 403);
        }

        string platformValue = string.IsNullOrWhiteSpace(challenge.RegistrationPlatform)
            ? "unknown"
            : challenge.RegistrationPlatform;

        var pendingBinding = new PendingDeviceBinding(
            challenge.RegistrationPublicKey,
            challenge.RegistrationKeyAlgorithm,
            _signatureVerifier.ComputeThumbprint(challenge.RegistrationPublicKey),
            deviceIdentifierHash,
            platformValue,
            challenge.RegistrationDeviceName);

        return new TrustedDeviceAuthResult(
            true,
            TrustedDeviceId: null,
            PendingBinding: pendingBinding,
            RequiresBinding: true);
    }

    public async Task<TrustedDeviceAuthResult> BindAttendanceDeviceAsync(
        Guid userId,
        Guid employeeId,
        Guid organizationId,
        PendingDeviceBinding pendingBinding,
        CancellationToken cancellationToken = default)
    {
        if (pendingBinding == null || userId == Guid.Empty || employeeId == Guid.Empty || organizationId == Guid.Empty)
        {
            return Invalid("DEVICE_NOT_TRUSTED", "اطلاعات اتصال دستگاه نامعتبر است.", 400);
        }

        var activeDevice = await _deviceRepository.GetActiveByEmployeeAsync(organizationId, employeeId, cancellationToken);
        if (activeDevice != null)
        {
            if (IsSameBinding(activeDevice, userId, pendingBinding))
            {
                return new TrustedDeviceAuthResult(true, TrustedDeviceId: activeDevice.Id);
            }

            return Invalid("DEVICE_ALREADY_BOUND", DeviceAlreadyBoundMessage, 403);
        }

        // Never create a second active binding when a (revoked/replaced) device already exists for
        // this employee. The new device must be activated through the manager-approved replacement flow.
        var priorDevices = await _deviceRepository.GetByEmployeeAsync(organizationId, employeeId, cancellationToken);
        if (priorDevices.Count > 0)
        {
            return Invalid("DEVICE_REVOKED", "دستگاه معتمد قبلی باطل یا جایگزین شده است. برای استفاده از دستگاه جدید، درخواست جایگزینی را ثبت و تایید مدیر مرکز را دریافت کنید.", 403);
        }

        DateTime nowUtc = DateTime.UtcNow;
        var device = new AriaHR.Modules.Identity.Domain.Entities.TrustedDevice
        {
            Id = Guid.NewGuid(),
            OrganizationId = organizationId,
            EmployeeId = employeeId,
            UserId = userId,
            Platform = pendingBinding.Platform,
            DeviceName = pendingBinding.DeviceName,
            PublicKey = pendingBinding.PublicKey,
            KeyAlgorithm = pendingBinding.KeyAlgorithm,
            PublicKeyThumbprint = pendingBinding.PublicKeyThumbprint,
            DeviceIdentifierHash = pendingBinding.DeviceIdentifierHash,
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
            Reason = "Automatic registration on first attendance",
            CreatedAtUtc = nowUtc,
            CreatedByUserId = userId
        };

        await _deviceRepository.AddAsync(device, cancellationToken);
        await _historyRepository.AddAsync(history, cancellationToken);

        try
        {
            await _deviceRepository.SaveChangesAsync(cancellationToken);
            return new TrustedDeviceAuthResult(true, TrustedDeviceId: device.Id);
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            // A concurrent request created the active binding first. Re-read it inside the same
            // transaction scope and accept only the same device; otherwise keep the winner unchanged.
            _deviceRepository.ClearChanges();

            var existing = await _deviceRepository.GetActiveByEmployeeAsync(organizationId, employeeId, cancellationToken);
            if (existing != null && IsSameBinding(existing, userId, pendingBinding))
            {
                return new TrustedDeviceAuthResult(true, TrustedDeviceId: existing.Id);
            }

            if (existing != null)
            {
                return Invalid("DEVICE_ALREADY_BOUND", DeviceAlreadyBoundMessage, 403);
            }

            return Invalid("DEVICE_NOT_TRUSTED", "ثبت دستگاه ممکن نشد.", 500);
        }
    }

    private static bool IsSameBinding(AriaHR.Modules.Identity.Domain.Entities.TrustedDevice device, Guid userId, PendingDeviceBinding pendingBinding)
    {
        return device.UserId == userId &&
               string.Equals(device.DeviceIdentifierHash, pendingBinding.DeviceIdentifierHash, StringComparison.Ordinal) &&
               string.Equals(device.PublicKeyThumbprint, pendingBinding.PublicKeyThumbprint, StringComparison.Ordinal);
    }

    private static TrustedDeviceAuthResult Invalid(string code, string message, int statusCode)
    {
        return new TrustedDeviceAuthResult(false, ErrorCode: code, ErrorMessage: message, StatusCode: statusCode);
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException exception)
    {
        const int DuplicateKey = 2601;
        const int UniqueConstraint = 2627;

        return exception.InnerException is SqlException sqlException &&
               (sqlException.Number == DuplicateKey || sqlException.Number == UniqueConstraint);
    }
}
