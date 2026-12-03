using AriaHR.Shared.Enums;

namespace AriaHR.Modules.Attendance.Application.UseCases;

public interface IGetMyAttendanceMethodUseCase
{
    /// <summary>
    /// Resolves the attendance authentication method of the current employee's own center.
    /// The lookup is fail-closed: an unknown or misconfigured center returns
    /// <see cref="AttendanceMethod.GpsAndQr"/>.
    /// </summary>
    Task<AttendanceMethod> ExecuteAsync(CancellationToken cancellationToken = default);
}
