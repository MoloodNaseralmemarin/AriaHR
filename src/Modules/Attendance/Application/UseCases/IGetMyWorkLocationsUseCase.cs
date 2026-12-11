using AriaHR.Modules.Attendance.Application.DTOs;

namespace AriaHR.Modules.Attendance.Application.UseCases;

public interface IGetMyWorkLocationsUseCase
{
    /// <summary>
    /// Active work locations of the signed-in employee's center, as selectable attendance sites.
    /// </summary>
    Task<IReadOnlyList<AvailableWorkLocationDto>> ExecuteAsync(CancellationToken cancellationToken = default);
}
