using AriaHR.Modules.Requests.Application.DTOs;

namespace AriaHR.Modules.Requests.Application.UseCases.ApproveIncentiveLeaveUsage;

public interface IApproveIncentiveLeaveUsageUseCase
{
    Task<IncentiveLeaveUsageDto> ExecuteAsync(
        Guid id,
        Guid userId,
        Guid userOrganizationId,
        bool isSystemAdmin,
        CancellationToken cancellationToken = default);
}