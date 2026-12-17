using AriaHR.Modules.Organization.Application.DTOs;

namespace AriaHR.Modules.Organization.Application.UseCases;

public interface IApproveDeviceReplacementRequestUseCase
{
    Task<DeviceReplacementRequestDto> ExecuteAsync(
        ApproveDeviceReplacementRequestDto request,
        CancellationToken cancellationToken = default);
}