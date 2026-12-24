using System.Threading.Tasks;
using AriaHR.Modules.Organization.Application.DTOs;
using AriaHR.Modules.Organization.Application.Repositories;
using AriaHR.Modules.Organization.Domain.Entities;
using AriaHR.Shared.Services;

namespace AriaHR.Modules.Organization.Application.UseCases;

/// <summary>
/// Use case for submitting a device replacement request.
/// Employee submits request to replace their currently registered device.
/// The request is pending manager approval.
/// </summary>
public class SubmitDeviceReplacementRequest : ISubmitDeviceReplacementRequestUseCase
{
    private readonly IDeviceReplacementRequestRepository _repository;
    private readonly ITrustedDeviceService _trustedDeviceService;
    private readonly IEmployeeLookupService _employeeLookupService;
    private readonly ICurrentUserService _currentUserService;
    private readonly AriaHR.Modules.Identity.Application.Services.IDeviceSignatureVerifier? _deviceSignatureVerifier;
    private readonly AriaHR.Modules.Identity.Application.Repositories.ITrustedDeviceRepository? _identityDeviceRepository;

    public SubmitDeviceReplacementRequest(
        IDeviceReplacementRequestRepository repository,
        ITrustedDeviceService trustedDeviceService,
        IEmployeeLookupService employeeLookupService,
        ICurrentUserService currentUserService,
        AriaHR.Modules.Identity.Application.Services.IDeviceSignatureVerifier? deviceSignatureVerifier = null,
        AriaHR.Modules.Identity.Application.Repositories.ITrustedDeviceRepository? identityDeviceRepository = null)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _trustedDeviceService = trustedDeviceService ?? throw new ArgumentNullException(nameof(trustedDeviceService));
        _employeeLookupService = employeeLookupService ?? throw new ArgumentNullException(nameof(employeeLookupService));
        _currentUserService = currentUserService ?? throw new ArgumentNullException(nameof(currentUserService));
        _deviceSignatureVerifier = deviceSignatureVerifier;
        _identityDeviceRepository = identityDeviceRepository;
    }

    public async Task<DeviceReplacementRequestDto> ExecuteAsync(
        SubmitDeviceReplacementRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUserService.UserId;
        if (userId == Guid.Empty)
        {
            throw new UnauthorizedAccessException("کاربر احراز هویت نشده است.");
        }

        if (string.IsNullOrWhiteSpace(request.NewDeviceId))
        {
            throw new InvalidOperationException("شناسه دستگاه جدید الزامی است.");
        }

        if (string.IsNullOrWhiteSpace(request.ReplacementReason))
        {
            throw new InvalidOperationException("دلیل درخواست تغییر دستگاه الزامی است.");
        }

        // Resolve employee identity from authenticated claims, never from the client.
        var employeeDetails = await _employeeLookupService.GetEmployeeDetailsByUserIdAsync(userId, cancellationToken);
        if (!employeeDetails.HasValue)
        {
            throw new UnauthorizedAccessException("اطلاعات کارمندی برای کاربر جاری یافت نشد.");
        }

        var (employeeId, organizationId) = employeeDetails.Value;

        Guid oldDeviceId;
        if (_identityDeviceRepository != null)
        {
            var identityActive = await _identityDeviceRepository.GetActiveByEmployeeAsync(organizationId, employeeId, cancellationToken);
            if (identityActive == null)
            {
                throw new InvalidOperationException("برای این کارمند دستگاه ثبت‌شده‌ای وجود ندارد. ابتدا دستگاه اولیه را ثبت کنید.");
            }
            oldDeviceId = identityActive.Id;
        }
        else
        {
            var activeDevice = await _trustedDeviceService.GetActiveDeviceAsync(employeeId, cancellationToken);
            if (activeDevice == null)
            {
                throw new InvalidOperationException("برای این کارمند دستگاه ثبت‌شده‌ای وجود ندارد. ابتدا دستگاه اولیه را ثبت کنید.");
            }
            oldDeviceId = activeDevice.Id;
        }

        // Check if employee already has a pending replacement request
        var existingPending = await _repository.GetPendingByEmployeeAsync(employeeId, cancellationToken);
        if (existingPending != null)
        {
            throw new InvalidOperationException("شما در حال حاضر یک درخواست تغییر دستگاه در انتظار تایید دارید. لطفاً ابتدا وضعیت درخواست فعلی را بررسی کنید.");
        }

        // Public key and algorithm are required for replacement.
        string? newPublicKey = string.IsNullOrWhiteSpace(request.NewDevicePublicKey) ? null : request.NewDevicePublicKey.Trim();
        string? newKeyAlgorithm = string.IsNullOrWhiteSpace(request.NewDeviceKeyAlgorithm) ? null : request.NewDeviceKeyAlgorithm.Trim().ToUpperInvariant();

        if (string.IsNullOrWhiteSpace(newPublicKey) || string.IsNullOrWhiteSpace(newKeyAlgorithm))
        {
            throw new InvalidOperationException("کلید عمومی و الگوریتم دستگاه جدید الزامی است.");
        }

        if (_deviceSignatureVerifier != null && !_deviceSignatureVerifier.IsValidPublicKey(newPublicKey, newKeyAlgorithm))
        {
            throw new InvalidOperationException("کلید عمومی یا الگوریتم دستگاه جدید نامعتبر است.");
        }

        using var sha = System.Security.Cryptography.SHA256.Create();
        string thumbprint = Convert.ToHexString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(newPublicKey.Trim()))).ToLowerInvariant();

        // Create the replacement request
        var replacementRequest = new DeviceReplacementRequest
        {
            EmployeeId = employeeId,
            OldTrustedDeviceId = oldDeviceId,
            NewDeviceId = request.NewDeviceId,
            NewDevicePublicKey = newPublicKey,
            NewDeviceKeyAlgorithm = newKeyAlgorithm,
            NewDevicePublicKeyThumbprint = thumbprint,
            NewDeviceIdentifierHash = AriaHR.Modules.Identity.Application.Services.DeviceIdentifierHasher.IsValid(request.NewDeviceId) ? AriaHR.Modules.Identity.Application.Services.DeviceIdentifierHasher.Hash(request.NewDeviceId) : null,
            NewDevicePlatform = string.IsNullOrWhiteSpace(request.NewDevicePlatform) ? "unknown" : request.NewDevicePlatform.Trim(),
            NewDeviceName = string.IsNullOrWhiteSpace(request.NewDeviceName) ? null : request.NewDeviceName.Trim(),
            ReplacementReason = request.ReplacementReason,
            Status = DeviceReplacementRequest.DeviceReplacementRequestStatus.Pending,
            OrganizationId = organizationId,
            CreatedAtUtc = DateTime.UtcNow
        };

        await _repository.AddAsync(replacementRequest, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);

        return MapToDto(replacementRequest);
    }

    private static DeviceReplacementRequestDto MapToDto(DeviceReplacementRequest request)
    {
        return new DeviceReplacementRequestDto
        {
            Id = request.Id,
            EmployeeId = request.EmployeeId,
            OldTrustedDeviceId = request.OldTrustedDeviceId,
            NewDeviceId = request.NewDeviceId,
            ReplacementReason = request.ReplacementReason,
            Status = (DeviceReplacementRequestDto.DeviceReplacementRequestStatus)request.Status,
            RejectionReason = request.RejectionReason,
            ApprovedByUserId = request.ApprovedByUserId,
            ApprovedAtUtc = request.ApprovedAtUtc,
            RejectedByUserId = request.RejectedByUserId,
            RejectedAtUtc = request.RejectedAtUtc,
            CancelledAtUtc = request.CancelledAtUtc,
            CreatedAtUtc = request.CreatedAtUtc,
            OrganizationId = request.OrganizationId,
            NewDeviceName = request.NewDeviceName,
            NewDevicePlatform = request.NewDevicePlatform
        };
    }
}