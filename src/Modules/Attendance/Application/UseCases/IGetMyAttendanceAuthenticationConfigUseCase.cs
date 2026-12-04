using AriaHR.Modules.Attendance.Application.DTOs;

namespace AriaHR.Modules.Attendance.Application.UseCases;

public interface IGetMyAttendanceAuthenticationConfigUseCase
{
    Task<AttendanceAuthenticationConfigDto> ExecuteAsync(CancellationToken cancellationToken = default);
}
