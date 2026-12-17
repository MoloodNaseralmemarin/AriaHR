using System.Threading.Tasks;
using AriaHR.Modules.Organization.Application.DTOs;
using AriaHR.Modules.Organization.Application.Repositories;
using AriaHR.Modules.Organization.Domain.Entities;
using AriaHR.Shared.Services;

namespace AriaHR.Modules.Organization.Application.UseCases;

/// <summary>
/// Use case for rejecting a device replacement request.
/// Center manager can reject a request and provide a reason.
/// </summary>
public class RejectDeviceReplacementRequest : IRejectDeviceReplacementRequestUseCase
{
    private readonly IDeviceReplacementRequestRepository _repository;
    private readonly ICurrentUserService _currentUserService;

    public RejectDeviceReplacementRequest(
        IDeviceReplacementRequestRepository repository,
        ICurrentUserService currentUserService)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _currentUserService = currentUserService ?? throw new ArgumentNullException(nameof(currentUserService));
    }

    public async Task<DeviceReplacementRequestDto> ExecuteAsync(
        RejectDeviceReplacementRequestDto request,
        CancellationToken cancellationToken = default)
    {
        // Validate the authenticated manager's permissions
        if (!_currentUserService.IsInRole("CenterManager") && !_currentUserService.IsInRole("SystemAdmin"))
        {
            throw new UnauthorizedAccessException("شما دسترسی رد درخواست تغییر دستگاه را ندارید.");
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

        // Verify the request is still pending (not already processed)
        if (replacementRequest.Status != DeviceReplacementRequest.DeviceReplacementRequestStatus.Pending)
        {
            throw new InvalidOperationException("این طلب already processed است.");
        }

        // Verify the employee belongs to the manager's authorized center
        if (!_currentUserService.IsInRole("SystemAdmin"))
        {
            var managerOrgId = _currentUserService.OrganizationId;
            if (!managerOrgId.HasValue || managerOrgId.Value == Guid.Empty || managerOrgId.Value != replacementRequest.OrganizationId)
            {
                throw new UnauthorizedAccessException("شما می‌توانید درخواست‌های مرکز‌های خود را رد کنید.");
            }
        }

        // Mark the request as Rejected
        replacementRequest.Status = DeviceReplacementRequest.DeviceReplacementRequestStatus.Rejected;
        replacementRequest.RejectionReason = request.RejectionReason;
        replacementRequest.RejectedByUserId = managerId;
        replacementRequest.RejectedAtUtc = DateTime.UtcNow;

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