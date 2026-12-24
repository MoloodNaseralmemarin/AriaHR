using AriaHR.Modules.Requests.Application.DTOs;

namespace AriaHR.Modules.Requests.Application.UseCases.CancelIncentiveLeaveUsage;

public interface ICancelIncentiveLeaveUsageUseCase
{
    Task ExecuteAsync(Guid id, Guid userId, CancellationToken cancellationToken = default);
}