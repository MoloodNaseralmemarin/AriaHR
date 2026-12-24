using AriaHR.Modules.Requests.Application.DTOs;

namespace AriaHR.Modules.Requests.Application.UseCases.UpdateIncentiveLeaveEntitlement;

public interface IUpdateIncentiveLeaveEntitlementUseCase
{
    Task<IncentiveLeaveEntitlementDto> ExecuteAsync(
        Guid id,
        UpdateIncentiveLeaveEntitlementRequest request,
        Guid userId,
        Guid userOrganizationId,
        bool isSystemAdmin,
        CancellationToken cancellationToken = default);
}