using AriaHR.Modules.Organization.Application.DTOs;
using AriaHR.Modules.Organization.Application.Helpers;
using AriaHR.Modules.Organization.Application.Repositories;
using AriaHR.Modules.Organization.Application.Services;
using AriaHR.Shared.Enums;

namespace AriaHR.Modules.Organization.Application.UseCases.UpdateOrganizationStatus;

public class UpdateOrganizationStatusUseCase : IUpdateOrganizationStatusUseCase
{
    private readonly IOrganizationRepository _organizationRepository;
    private readonly IOrganizationLoginLookupService _loginLookupService;
    private readonly IWorkLocationRepository _workLocationRepository;

    public UpdateOrganizationStatusUseCase(
        IOrganizationRepository organizationRepository,
        IOrganizationLoginLookupService loginLookupService,
        IWorkLocationRepository workLocationRepository)
    {
        _organizationRepository = organizationRepository ?? throw new ArgumentNullException(nameof(organizationRepository));
        _loginLookupService = loginLookupService ?? throw new ArgumentNullException(nameof(loginLookupService));
        _workLocationRepository = workLocationRepository ?? throw new ArgumentNullException(nameof(workLocationRepository));
    }

    public async Task<OrganizationDto> ExecuteAsync(
        Guid organizationId,
        CenterStatusUpdateRequestDto request,
        Guid currentUserId,
        CancellationToken cancellationToken = default)
    {
        if (organizationId == Guid.Empty)
        {
            throw new ArgumentException("شناسه مرکز الزامی است.", nameof(organizationId));
        }

        if (request == null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        var reason = request.Reason?.Trim();

        if (!request.IsActive)
        {
            if (string.IsNullOrWhiteSpace(reason))
            {
                throw new ArgumentException("دلیل غیرفعال‌سازی مرکز الزامی است.", nameof(request.Reason));
            }

            if (reason.Length < 5)
            {
                throw new ArgumentException("دلیل غیرفعال‌سازی باید حداقل ۵ کاراکتر باشد.", nameof(request.Reason));
            }

            if (reason.Length > 500)
            {
                throw new ArgumentException("دلیل غیرفعال‌سازی نمی‌تواند بیشتر از ۵۰۰ کاراکتر باشد.", nameof(request.Reason));
            }
        }

        var organization = await _organizationRepository.GetByIdAsync(organizationId, cancellationToken);
        if (organization == null)
        {
            throw new KeyNotFoundException("مرکز مورد نظر یافت نشد.");
        }

        // A center configured for GPS + QR cannot be activated while no active work location can produce a
        // valid QR code, otherwise employees would be locked out of attendance registration.
        if (request.IsActive &&
            !organization.IsActive &&
            organization.AttendanceMethod == AttendanceMethod.GpsAndQr)
        {
            await EnsureQrConfigurationAsync(organization.Id, cancellationToken);
        }

        organization.IsActive = request.IsActive;
        organization.DeactivationReason = request.IsActive ? null : reason;
        organization.UpdatedAtUtc = DateTime.UtcNow;
        organization.UpdatedByUserId = currentUserId;

        await _organizationRepository.SaveChangesAsync(cancellationToken);

        ManagerLoginState? loginState = null;
        if (!string.IsNullOrWhiteSpace(organization.ManagerMobile))
        {
            var states = await _loginLookupService.GetManagerLoginStatesAsync(
                new[] { organization.ManagerMobile },
                cancellationToken);
            states.TryGetValue(organization.ManagerMobile.Trim(), out loginState);
        }

        return new OrganizationDto
        {
            Id = organization.Id,
            Name = organization.Name,
            Code = organization.Code,
            OrganizationType = organization.OrganizationType,
            AttendanceMethod = organization.AttendanceMethod,
            NationalIdentifier = organization.NationalIdentifier,
            Phone = organization.Phone,
            Address = organization.Address,
            ManagerFirstName = organization.ManagerFirstName,
            ManagerLastName = organization.ManagerLastName,
            ManagerMobile = organization.ManagerMobile,
            ManagerUserId = loginState?.UserId,
            IsManagerLoginEnabled = GetOrganizationById.GetOrganizationByIdUseCase.IsLoginEnabled(loginState, organization.Id),
            IsActive = organization.IsActive,
            DeactivationReason = organization.DeactivationReason,
            CreatedAtUtc = organization.CreatedAtUtc,
            CreatedByUserId = organization.CreatedByUserId,
            UpdatedAtUtc = organization.UpdatedAtUtc
        };
    }

    private async Task EnsureQrConfigurationAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        var workLocations = await _workLocationRepository.GetByOrganizationIdAsync(organizationId, cancellationToken);
        CenterAttendanceMethodRules.EnsureQrConfigurationIsReady(workLocations);
    }
}
