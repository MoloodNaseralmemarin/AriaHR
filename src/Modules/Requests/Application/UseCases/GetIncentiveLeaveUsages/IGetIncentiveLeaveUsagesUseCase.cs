using AriaHR.Modules.Requests.Application.DTOs;

namespace AriaHR.Modules.Requests.Application.UseCases.GetIncentiveLeaveUsages;

public interface IGetIncentiveLeaveUsagesUseCase
{
    Task<IReadOnlyList<IncentiveLeaveUsageDto>> ExecuteAsync(
        Guid? employeeId,
        Guid? entitlementId,
        Guid? organizationId,
        Guid userOrganizationId,
        bool isSystemAdmin,
        CancellationToken cancellationToken = default);
}