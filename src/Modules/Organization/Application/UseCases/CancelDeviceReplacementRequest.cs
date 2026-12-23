using System.Threading.Tasks;
using AriaHR.Modules.Organization.Application.DTOs;
using AriaHR.Modules.Organization.Application.Repositories;
using AriaHR.Modules.Organization.Domain.Entities;
using AriaHR.Shared.Services;

namespace AriaHR.Modules.Organization.Application.UseCases;

/// <summary>
/// Use case for canceling a device replacement request.
/// Employees can cancel their own pending requests.
/// Managers can cancel any pending request in their center.
/// </summary>
public class CancelDeviceReplacementRequest : ICancelDeviceReplacementRequestUseCase
{
    private readonly IDeviceReplacementRequestRepository _repository;
    private readonly IEmployeeLookupService _employeeLookupService;
    private readonly ICurrentUserService _currentUserService;

    public CancelDeviceReplacementRequest(
        IDeviceReplacementRequestRepository repository,
        IEmployeeLookupService employeeLookupService,
        ICurrentUserService currentUserService)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _employeeLookupService = employeeLookupService ?? throw new ArgumentNullException(nameof(employeeLookupService));
        _currentUserService = currentUserService ?? throw new ArgumentNullException(nameof(currentUserService));
    }

    public async Task<DeviceReplacementRequestDto> ExecuteAsync(
        Guid requestId,
        Guid cancellingUserId,
        CancellationToken cancellationToken = default)
    {
        var request = await _repository.GetByIdAsync(requestId, cancellationToken);
        if (request == null)
        {
            throw new InvalidOperationException("درخواست تغییر دستگاه یافت نشد.");
        }

        // Check if the request is still pending
        if (request.Status != DeviceReplacementRequest.DeviceReplacementRequestStatus.Pending)
        {
            throw new InvalidOperationException("این طلب دیگر pending نیست و قابل لغو نیست.");
        }

        // Determine if the cancelling user is authorized
        bool isAuthorized = false;

        if (_currentUserService.IsInRole("SystemAdmin"))
        {
            isAuthorized = true;
        }
        else if (_currentUserService.IsInRole("CenterManager"))
        {
            // Center manager can cancel requests for their center
            isAuthorized = request.OrganizationId == _currentUserService.OrganizationId;
        }
        else
        {
            // Employee can only cancel their own request.
            // Resolve identity from the authenticated user, never from a client-supplied id.
            var employeeDetails = await _employeeLookupService.GetEmployeeDetailsByUserIdAsync(
                _currentUserService.UserId,
                cancellationToken);

            isAuthorized = employeeDetails.HasValue && request.EmployeeId == employeeDetails.Value.EmployeeId;
        }

        if (!isAuthorized)
        {
            throw new UnauthorizedAccessException("شما دسترسی لغو این درخواست را ندارید.");
        }

        // Cancel the request
        request.Status = DeviceReplacementRequest.DeviceReplacementRequestStatus.Cancelled;
        request.CancelledAtUtc = DateTime.UtcNow;
        request.NewDeviceId = string.Empty;
        request.RejectionReason = "درخواست توسط درخواست‌کننده لغو شد.";

        await _repository.UpdateAsync(request, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);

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
            OrganizationId = request.OrganizationId
        };
    }
}