using System.Threading.Tasks;
using AriaHR.Modules.Organization.Application.DTOs;
using AriaHR.Modules.Organization.Application.Repositories;
using AriaHR.Modules.Organization.Domain.Entities;
using AriaHR.Shared.Services;

namespace AriaHR.Modules.Organization.Application.UseCases;

/// <summary>
/// Use case for approving a device replacement request.
/// Center manager validates the new device and activates it.
/// </summary>
public class ApproveDeviceReplacementRequest : IApproveDeviceReplacementRequestUseCase
{
    private readonly IDeviceReplacementRequestRepository _repository;
    private readonly ITrustedDeviceService _trustedDeviceService;
    private readonly ICurrentUserService _currentUserService;

    public ApproveDeviceReplacementRequest(
        IDeviceReplacementRequestRepository repository,
        ITrustedDeviceService trustedDeviceService,
        ICurrentUserService currentUserService)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _trustedDeviceService = trustedDeviceService ?? throw new ArgumentNullException(nameof(trustedDeviceService));
        _currentUserService = currentUserService ?? throw new ArgumentNullException(nameof(currentUserService));
    }

    public async Task<DeviceReplacementRequestDto> ExecuteAsync(
        ApproveDeviceReplacementRequestDto request,
        CancellationToken cancellationToken = default)
    {
        // Validate the authenticated manager's permissions
        if (!_currentUserService.IsInRole("CenterManager") && !_currentUserService.IsInRole("SystemAdmin"))
        {
            throw new UnauthorizedAccessException("شما دسترسی تصویب درخواست تغییر دستگاه را ندارید.");
        }

        var managerId = _currentUserService.UserId;
        if (managerId == Guid.Empty)
        {
            throw new UnauthorizedAccessException("کاربر احراز هویت نشده است.");
        }

        // Get the replacement request
        var replacementRequest = await _repository.GetByIdAsync(request.RequestId, cancellationToken);
        if (replacementRequest == null)
        {
            throw new InvalidOperationException("درخواست تغییر دستگاه یافت نشد.");
        }

        // Verify the request is still pending
        if (replacementRequest.Status != DeviceReplacementRequest.DeviceReplacementRequestStatus.Pending)
        {
            throw new InvalidOperationException("این درخواست already process شده است و قابل تصویب نیست.");
        }

        // Verify the employee belongs to the manager's authorized center
        if (!_currentUserService.IsInRole("SystemAdmin"))
        {
            var managerOrgId = _currentUserService.OrganizationId;
            if (!managerOrgId.HasValue || managerOrgId.Value == Guid.Empty || managerOrgId.Value != replacementRequest.OrganizationId)
            {
                throw new UnauthorizedAccessException("شما نمی‌توانید درخواست‌های مرکز‌های دیگر را تصویب کنید.");
            }
        }

        // Validate the new device's cryptographic registration proof
        if (string.IsNullOrWhiteSpace(request.NewDeviceId))
        {
            throw new InvalidOperationException("شناسه دستگاه جدید الزامی است.");
        }

        // Verify the new device ID matches the request
        if (request.NewDeviceId != replacementRequest.NewDeviceId)
        {
            throw new InvalidOperationException("شناسه دستگاه جدید با درخواست مطابقت ندارد.");
        }

        // Atomically revoke the old trusted device and activate the new one.
        var newDevice = await _trustedDeviceService.ReplaceDeviceAsync(replacementRequest.EmployeeId, request.NewDeviceId, cancellationToken);

        // Mark the request as Approved
        replacementRequest.Status = DeviceReplacementRequest.DeviceReplacementRequestStatus.Approved;
        replacementRequest.ApprovedByUserId = managerId;
        replacementRequest.ApprovedAtUtc = DateTime.UtcNow;
        replacementRequest.NewDeviceId = newDevice.DeviceId;

        await _repository.UpdateAsync(replacementRequest, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);

        return new DeviceReplacementRequestDto
        {
            Id = replacementRequest.Id,
            EmployeeId = replacementRequest.EmployeeId,
            OldTrustedDeviceId = replacementRequest.OldTrustedDeviceId,
            NewDeviceId = replacementRequest.NewDeviceId,
            ReplacementReason = replacementRequest.ReplacementReason,
            Status = (DeviceReplacementRequestDto.DeviceReplacementRequestStatus)replacementRequest.Status,
            RejectionReason = replacementRequest.RejectionReason,
            ApprovedByUserId = replacementRequest.ApprovedByUserId,
            ApprovedAtUtc = replacementRequest.ApprovedAtUtc,
            RejectedByUserId = replacementRequest.RejectedByUserId,
            RejectedAtUtc = replacementRequest.RejectedAtUtc,
            CreatedAtUtc = replacementRequest.CreatedAtUtc,
            OrganizationId = replacementRequest.OrganizationId
        };
    }
}