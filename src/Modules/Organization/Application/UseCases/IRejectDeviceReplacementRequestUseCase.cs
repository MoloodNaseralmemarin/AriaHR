using AriaHR.Modules.Organization.Application.DTOs;

namespace AriaHR.Modules.Organization.Application.UseCases;

public interface IRejectDeviceReplacementRequestUseCase
{
    Task<DeviceReplacementRequestDto> ExecuteAsync(
        RejectDeviceReplacementRequestDto request,
        CancellationToken cancellationToken = default);
}