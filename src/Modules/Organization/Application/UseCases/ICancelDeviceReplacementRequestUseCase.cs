using AriaHR.Modules.Organization.Application.DTOs;

namespace AriaHR.Modules.Organization.Application.UseCases;

public interface ICancelDeviceReplacementRequestUseCase
{
    Task<DeviceReplacementRequestDto> ExecuteAsync(
        Guid requestId,
        Guid cancellingUserId,
        CancellationToken cancellationToken = default);
}