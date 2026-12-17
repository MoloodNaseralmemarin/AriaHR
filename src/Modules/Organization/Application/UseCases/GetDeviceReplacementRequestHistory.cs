using System.Collections.Generic;
using System.Threading.Tasks;
using AriaHR.Modules.Organization.Application.DTOs;
using AriaHR.Modules.Organization.Application.Repositories;
using AriaHR.Modules.Organization.Domain.Entities;
using AriaHR.Shared.Services;

namespace AriaHR.Modules.Organization.Application.UseCases;

/// <summary>
/// Use case for getting device replacement request history.
/// Center managers can get pending requests for their center.
/// Employees can get their own request history.
/// </summary>
public class GetDeviceReplacementRequestHistory : IGetDeviceReplacementRequestHistoryUseCase
{
    private readonly IDeviceReplacementRequestRepository _repository;
    private readonly ICurrentUserService _currentUserService;

    public GetDeviceReplacementRequestHistory(
        IDeviceReplacementRequestRepository repository,
        ICurrentUserService currentUserService)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _currentUserService = currentUserService ?? throw new ArgumentNullException(nameof(currentUserService));
    }

    public async Task<IReadOnlyList<DeviceReplacementRequestDto>> GetPendingRequestsAsync(
        Guid centerId,
        CancellationToken cancellationToken = default)
    {
        var queries = await _repository.GetPendingByCenterAsync(centerId, cancellationToken);
        return MapToDtoList(queries);
    }

    public async Task<DeviceReplacementRequestDto?> GetPendingRequestAsync(
        Guid employeeId,
        CancellationToken cancellationToken = default)
    {
        var request = await _repository.GetPendingByEmployeeAsync(employeeId, cancellationToken);
        return request != null ? MapToDto(request) : null;
    }

    public async Task<DeviceReplacementRequestDto?> GetRequestDetailsAsync(
        Guid requestId,
        CancellationToken cancellationToken = default)
    {
        var request = await _repository.GetByIdAsync(requestId, cancellationToken);
        return request != null ? MapToDto(request) : null;
    }

    public async Task<IReadOnlyList<DeviceReplacementRequestDto>> GetEmployeeHistoryAsync(
        Guid employeeId,
        Guid centerId,
        CancellationToken cancellationToken = default)
    {
        var queries = await _repository.GetHistoryByEmployeeAsync(employeeId, centerId, cancellationToken);
        return MapToDtoList(queries);
    }

    private static List<DeviceReplacementRequestDto> MapToDtoList(IEnumerable<DeviceReplacementRequest> requests)
    {
        return new List<DeviceReplacementRequestDto>(requests.Select(MapToDto));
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
            CreatedAtUtc = request.CreatedAtUtc,
            OrganizationId = request.OrganizationId
        };
    }
}