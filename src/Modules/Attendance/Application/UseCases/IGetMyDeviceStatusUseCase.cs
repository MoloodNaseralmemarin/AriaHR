namespace AriaHR.Modules.Attendance.Application.UseCases;

using AriaHR.Modules.Attendance.Application.DTOs;

public interface IGetMyDeviceStatusUseCase
{
    Task<DeviceStatusDto> ExecuteAsync(CancellationToken cancellationToken = default);
}