using AriaHR.Modules.Organization.Application.DTOs;
using AriaHR.Modules.Organization.Application.Repositories;
using AriaHR.Modules.Organization.Application.Services;

namespace AriaHR.Modules.Organization.Application.UseCases.GetOrganizationById;

public class GetOrganizationByIdUseCase : IGetOrganizationByIdUseCase
{
    private readonly IOrganizationRepository _organizationRepository;
    private readonly IOrganizationLoginLookupService _loginLookupService;

    public GetOrganizationByIdUseCase(
        IOrganizationRepository organizationRepository,
        IOrganizationLoginLookupService loginLookupService)
    {
        _organizationRepository = organizationRepository ?? throw new ArgumentNullException(nameof(organizationRepository));
        _loginLookupService = loginLookupService ?? throw new ArgumentNullException(nameof(loginLookupService));
    }

    public async Task<OrganizationDto> ExecuteAsync(
        Guid organizationId,
        CancellationToken cancellationToken = default)
    {
        if (organizationId == Guid.Empty)
        {
            throw new ArgumentException("شناسه مرکز الزامی است.", nameof(organizationId));
        }

        var organization = await _organizationRepository.GetByIdAsync(organizationId, cancellationToken);
        if (organization == null)
        {
            throw new KeyNotFoundException("مرکز مورد نظر یافت نشد.");
        }

        var loginState = await GetLoginStateAsync(organization.ManagerMobile, cancellationToken);

        return new OrganizationDto
        {
            Id = organization.Id,
            Name = organization.Name,
            Code = organization.Code,
            OrganizationType = organization.OrganizationType,
            NationalIdentifier = organization.NationalIdentifier,
            Phone = organization.Phone,
            Address = organization.Address,
            ManagerFirstName = organization.ManagerFirstName,
            ManagerLastName = organization.ManagerLastName,
            ManagerMobile = organization.ManagerMobile,
            ManagerUserId = loginState?.UserId,
            IsManagerLoginEnabled = IsLoginEnabled(loginState, organization.Id),
            IsActive = organization.IsActive,
            AttendanceMethod = organization.AttendanceMethod,
            DeactivationReason = organization.DeactivationReason,
            CreatedAtUtc = organization.CreatedAtUtc,
            CreatedByUserId = organization.CreatedByUserId,
            UpdatedAtUtc = organization.UpdatedAtUtc
        };
    }

    private async Task<ManagerLoginState?> GetLoginStateAsync(
        string? mobile,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(mobile))
        {
            return null;
        }

        var states = await _loginLookupService.GetManagerLoginStatesAsync(new[] { mobile }, cancellationToken);
        return states.TryGetValue(mobile.Trim(), out var state) ? state : null;
    }

    internal static bool IsLoginEnabled(ManagerLoginState? state, Guid organizationId)
    {
        return state != null
            && state.IsActive
            && state.HasCenterManagerRole
            && state.OrganizationId == organizationId;
    }
}
