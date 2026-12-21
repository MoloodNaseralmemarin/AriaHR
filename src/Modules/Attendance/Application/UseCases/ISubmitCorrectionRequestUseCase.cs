using AriaHR.Modules.Attendance.Application.DTOs;

namespace AriaHR.Modules.Attendance.Application.UseCases;

public interface ISubmitCorrectionRequestUseCase
{
    Task<AttendanceCorrectionRequestDto> ExecuteAsync(SubmitCorrectionRequestDto request, CancellationToken cancellationToken = default);
}