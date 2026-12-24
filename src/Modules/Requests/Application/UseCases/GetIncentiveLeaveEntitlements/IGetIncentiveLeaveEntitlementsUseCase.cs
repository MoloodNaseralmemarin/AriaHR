using AriaHR.Modules.Requests.Application.DTOs;

namespace AriaHR.Modules.Requests.Application.UseCases.GetIncentiveLeaveEntitlements;

public interface IGetIncentiveLeaveEntitlementsUseCase
{
    Task<IReadOnlyList<IncentiveLeaveEntitlementDto>> ExecuteAsync(
        Guid? employeeId,
        Guid? organizationId,
        Guid userOrganizationId,
        bool isSystemAdmin,
        CancellationToken cancellationToken = default);
}