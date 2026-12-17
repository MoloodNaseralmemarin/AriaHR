using AriaHR.Modules.Organization.Application.DTOs;

namespace AriaHR.Modules.Organization.Application.UseCases;

public interface ISubmitDeviceReplacementRequestUseCase
{
    Task<DeviceReplacementRequestDto> ExecuteAsync(
        SubmitDeviceReplacementRequestDto request,
        CancellationToken cancellationToken = default);
}