using AriaHR.Modules.Organization.Application.DTOs;
using AriaHR.Shared.Enums;

namespace AriaHR.Modules.Organization.Application.UseCases.UpdateAttendanceMethod;

public interface IUpdateCenterAttendanceMethodUseCase
{
    Task<AttendanceMethodResponseDto> ExecuteAsync(
        Guid organizationId,
        AttendanceMethod attendanceMethod,
        Guid currentUserId,
        CancellationToken cancellationToken = default);
}
