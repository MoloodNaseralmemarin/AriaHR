using AriaHR.Modules.Attendance.Application.DTOs;

namespace AriaHR.Modules.Attendance.Application.UseCases;

public interface IGetMyAttendanceSummaryUseCase
{
    Task<IReadOnlyList<DailyAttendanceSummaryDto>> ExecuteAsync(
        DateOnly? startDate = null,
        DateOnly? endDate = null,
        CancellationToken cancellationToken = default);
}
