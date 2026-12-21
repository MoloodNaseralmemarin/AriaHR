using AriaHR.Modules.Attendance.Application.DTOs;

namespace AriaHR.Modules.Attendance.Application.UseCases;

public interface IGetPendingCorrectionRequestsUseCase
{
    Task<IReadOnlyList<AttendanceCorrectionRequestDto>> ExecuteAsync(Guid? organizationId = null, Guid? centerId = null, CancellationToken cancellationToken = default);
}