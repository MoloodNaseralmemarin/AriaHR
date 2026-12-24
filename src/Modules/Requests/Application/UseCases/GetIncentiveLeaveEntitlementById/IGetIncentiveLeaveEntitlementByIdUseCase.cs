using AriaHR.Modules.Requests.Application.DTOs;

namespace AriaHR.Modules.Requests.Application.UseCases.GetIncentiveLeaveEntitlementById;

public interface IGetIncentiveLeaveEntitlementByIdUseCase
{
    Task<IncentiveLeaveEntitlementDto?> ExecuteAsync(
        Guid id,
        Guid userOrganizationId,
        bool isSystemAdmin,
        CancellationToken cancellationToken = default);
}