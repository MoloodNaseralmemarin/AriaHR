using AriaHR.Modules.Attendance.Application.DTOs;

namespace AriaHR.Modules.Attendance.Application.UseCases;

public interface IReviewCorrectionRequestUseCase
{
    Task<AttendanceCorrectionRequestDto> ExecuteAsync(Guid requestId, ReviewCorrectionRequestDto review, CancellationToken cancellationToken = default);
}