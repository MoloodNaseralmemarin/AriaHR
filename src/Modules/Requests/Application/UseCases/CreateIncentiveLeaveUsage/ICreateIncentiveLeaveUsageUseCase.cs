using AriaHR.Modules.Requests.Application.DTOs;

namespace AriaHR.Modules.Requests.Application.UseCases.CreateIncentiveLeaveUsage;

public interface ICreateIncentiveLeaveUsageUseCase
{
    Task<IncentiveLeaveUsageDto> ExecuteAsync(
        CreateIncentiveLeaveUsageRequest request,
        Guid userId,
        CancellationToken cancellationToken = default);
}