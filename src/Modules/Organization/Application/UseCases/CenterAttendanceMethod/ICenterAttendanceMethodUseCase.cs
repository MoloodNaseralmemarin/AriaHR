using AriaHR.Modules.Organization.Application.DTOs;
using AriaHR.Shared.Enums;

namespace AriaHR.Modules.Organization.Application.UseCases.CenterAttendanceMethod;

/// <summary>
/// Reads and updates the attendance authentication method of a single center.
/// </summary>
public interface ICenterAttendanceMethodUseCase
{
    Task<AttendanceMethodResponseDto> GetAsync(
        Guid organizationId,
        bool isSystemAdmin,
        Guid? userOrganizationId,
        CancellationToken cancellationToken = default);

    Task<AttendanceMethodResponseDto> UpdateAsync(
        Guid organizationId,
        AttendanceMethod attendanceMethod,
        bool isSystemAdmin,
        Guid? userOrganizationId,
        CancellationToken cancellationToken = default);
}
