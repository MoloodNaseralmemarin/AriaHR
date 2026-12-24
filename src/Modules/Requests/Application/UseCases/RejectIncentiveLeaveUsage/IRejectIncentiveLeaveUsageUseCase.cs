using AriaHR.Modules.Requests.Application.DTOs;

namespace AriaHR.Modules.Requests.Application.UseCases.RejectIncentiveLeaveUsage;

public interface IRejectIncentiveLeaveUsageUseCase
{
    Task<IncentiveLeaveUsageDto> ExecuteAsync(
        Guid id,
        string reason,
        Guid userId,
        Guid userOrganizationId,
        bool isSystemAdmin,
        CancellationToken cancellationToken = default);
}