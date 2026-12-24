using AriaHR.Modules.Identity.Application.DTOs;

namespace AriaHR.Modules.Identity.Application.UseCases;

public interface IGetMyTrustedDevicesUseCase
{
    Task<MyTrustedDevicesResponse> ExecuteAsync(CancellationToken cancellationToken = default);
}
