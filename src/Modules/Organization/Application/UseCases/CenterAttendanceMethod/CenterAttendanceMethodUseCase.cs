using AriaHR.Modules.Organization.Application.DTOs;
using AriaHR.Modules.Organization.Application.Helpers;
using AriaHR.Modules.Organization.Application.Repositories;
using AriaHR.Shared.Enums;

namespace AriaHR.Modules.Organization.Application.UseCases.CenterAttendanceMethod;

/// <summary>
/// Legacy center-level attendance setting.
/// Attendance verification is configured per work location, and the attendance endpoints read the mode of the
/// selected work location only. This setting is kept so the existing center settings API keeps working; it has
/// no effect on attendance registration and must not be used as a fallback.
/// Authorization, method validation and QR readiness all live here so the API layer only translates HTTP.
/// </summary>
public class CenterAttendanceMethodUseCase : ICenterAttendanceMethodUseCase
{
    private readonly IOrganizationRepository _organizationRepository;
    private readonly IWorkLocationRepository _workLocationRepository;

    public CenterAttendanceMethodUseCase(
        IOrganizationRepository organizationRepository,
        IWorkLocationRepository workLocationRepository)
    {
        _organizationRepository = organizationRepository ?? throw new ArgumentNullException(nameof(organizationRepository));
        _workLocationRepository = workLocationRepository ?? throw new ArgumentNullException(nameof(workLocationRepository));
    }

    public async Task<AttendanceMethodResponseDto> GetAsync(
        Guid organizationId,
        bool isSystemAdmin,
        Guid? userOrganizationId,
        CancellationToken cancellationToken = default)
    {
        var organization = await LoadAuthorizedOrganizationAsync(
            organizationId,
            isSystemAdmin,
            userOrganizationId,
            cancellationToken);

        return new AttendanceMethodResponseDto
        {
            OrganizationId = organization.Id,
            AttendanceMethod = organization.AttendanceMethod
        };
    }

    public async Task<AttendanceMethodResponseDto> UpdateAsync(
        Guid organizationId,
        AttendanceMethod attendanceMethod,
        bool isSystemAdmin,
        Guid? userOrganizationId,
        CancellationToken cancellationToken = default)
    {
        CenterAttendanceMethodRules.EnsureSupported(attendanceMethod);

        var organization = await LoadAuthorizedOrganizationAsync(
            organizationId,
            isSystemAdmin,
            userOrganizationId,
            cancellationToken);

        bool isSwitchingToQr = attendanceMethod == AttendanceMethod.GpsAndQr &&
                               organization.AttendanceMethod != AttendanceMethod.GpsAndQr;

        if (isSwitchingToQr)
        {
            var workLocations = await _workLocationRepository.GetByOrganizationIdAsync(organization.Id, cancellationToken);
            CenterAttendanceMethodRules.EnsureQrConfigurationIsReady(workLocations);
        }

        if (organization.AttendanceMethod != attendanceMethod)
        {
            organization.AttendanceMethod = attendanceMethod;
            organization.UpdatedAtUtc = DateTime.UtcNow;
            await _organizationRepository.SaveChangesAsync(cancellationToken);
        }

        return new AttendanceMethodResponseDto
        {
            OrganizationId = organization.Id,
            AttendanceMethod = organization.AttendanceMethod
        };
    }

    private async Task<Domain.Entities.Organization> LoadAuthorizedOrganizationAsync(
        Guid organizationId,
        bool isSystemAdmin,
        Guid? userOrganizationId,
        CancellationToken cancellationToken)
    {
        if (organizationId == Guid.Empty)
        {
            throw new ArgumentException("شناسه مرکز الزامی است.", nameof(organizationId));
        }

        if (!isSystemAdmin)
        {
            if (!userOrganizationId.HasValue ||
                userOrganizationId.Value == Guid.Empty ||
                userOrganizationId.Value != organizationId)
            {
                throw new UnauthorizedAccessException("شما دسترسی به تنظیمات این مرکز را ندارید.");
            }
        }

        var organization = await _organizationRepository.GetByIdAsync(organizationId, cancellationToken);
        if (organization == null)
        {
            throw new KeyNotFoundException("مرکز مورد نظر یافت نشد.");
        }

        return organization;
    }
}
