using AriaHR.Modules.Requests.Application.DTOs;

namespace AriaHR.Modules.Requests.Application.UseCases.DeactivateIncentiveLeaveEntitlement;

public interface IDeactivateIncentiveLeaveEntitlementUseCase
{
    Task<IncentiveLeaveEntitlementDto> ExecuteAsync(
        Guid id,
        string reason,
        Guid userId,
        Guid userOrganizationId,
        bool isSystemAdmin,
        CancellationToken cancellationToken = default);
}