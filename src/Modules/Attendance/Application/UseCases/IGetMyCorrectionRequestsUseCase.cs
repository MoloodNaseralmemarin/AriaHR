using AriaHR.Modules.Attendance.Application.DTOs;

namespace AriaHR.Modules.Attendance.Application.UseCases;

public interface IGetMyCorrectionRequestsUseCase
{
    Task<IReadOnlyList<AttendanceCorrectionRequestDto>> ExecuteAsync(CancellationToken cancellationToken = default);
}