using AriaHR.Modules.Organization.Application.DTOs;
using AriaHR.Modules.Organization.Application.Repositories;
using AriaHR.Modules.Organization.Application.Validators;
using AriaHR.Shared.Enums;

namespace AriaHR.Modules.Organization.Application.UseCases.UpdateAttendanceMethod;

/// <summary>
/// Changes the attendance authentication method of a single center.
/// The method is validated before it is persisted, and switching to GPS_AND_QR is refused while the
/// center's QR code configuration is incomplete.
/// </summary>
public class UpdateCenterAttendanceMethodUseCase : IUpdateCenterAttendanceMethodUseCase
{
    private readonly IOrganizationRepository _organizationRepository;
    private readonly IWorkLocationRepository _workLocationRepository;

    public UpdateCenterAttendanceMethodUseCase(
        IOrganizationRepository organizationRepository,
        IWorkLocationRepository workLocationRepository)
    {
        _organizationRepository = organizationRepository ?? throw new ArgumentNullException(nameof(organizationRepository));
        _workLocationRepository = workLocationRepository ?? throw new ArgumentNullException(nameof(workLocationRepository));
    }

    public async Task<AttendanceMethodResponseDto> ExecuteAsync(
        Guid organizationId,
        AttendanceMethod attendanceMethod,
        Guid currentUserId,
        CancellationToken cancellationToken = default)
    {
        if (organizationId == Guid.Empty)
        {
            throw new ArgumentException("شناسه مرکز الزامی است.", nameof(organizationId));
        }

        var validatedMethod = AttendanceMethodInputValidator.Validate(attendanceMethod);

        var organization = await _organizationRepository.GetByIdAsync(organizationId, cancellationToken);
        if (organization == null)
        {
            throw new KeyNotFoundException("مرکز مورد نظر یافت نشد.");
        }

        if (organization.AttendanceMethod != validatedMethod)
        {
            await AttendanceMethodInputValidator.EnsureMethodChangeAllowedAsync(
                organizationId,
                organization.AttendanceMethod,
                validatedMethod,
                _workLocationRepository,
                cancellationToken);

            organization.AttendanceMethod = validatedMethod;
            organization.UpdatedAtUtc = DateTime.UtcNow;
            organization.UpdatedByUserId = currentUserId == Guid.Empty ? null : currentUserId;

            await _organizationRepository.SaveChangesAsync(cancellationToken);
        }

        return new AttendanceMethodResponseDto
        {
            OrganizationId = organization.Id,
            AttendanceMethod = organization.AttendanceMethod
        };
    }
}
