using AriaHR.Modules.Requests.Application.DTOs;

namespace AriaHR.Modules.Requests.Application.UseCases.CreateIncentiveLeaveEntitlement;

public interface ICreateIncentiveLeaveEntitlementUseCase
{
    Task<IncentiveLeaveEntitlementDto> ExecuteAsync(
        CreateIncentiveLeaveEntitlementRequest request,
        Guid userId,
        Guid userOrganizationId,
        bool isSystemAdmin,
        CancellationToken cancellationToken = default);
}