using AriaHR.Modules.Requests.Application.DTOs;

namespace AriaHR.Modules.Requests.Application.UseCases.GetIncentiveLeaveBalance;

public interface IGetIncentiveLeaveBalanceUseCase
{
    Task<IncentiveLeaveBalanceDto> ExecuteAsync(
        Guid entitlementId,
        Guid userId,
        Guid userOrganizationId,
        bool isSystemAdmin,
        CancellationToken cancellationToken = default);
}