using AriaHR.Modules.Organization.Application.DTOs;
using AriaHR.Modules.Organization.Application.Repositories;
using AriaHR.Modules.Organization.Application.Services;
using AriaHR.Modules.Organization.Application.UseCases.GetOrganizationById;

namespace AriaHR.Modules.Organization.Application.UseCases.GetOrganizations;

public class GetOrganizationsUseCase : IGetOrganizationsUseCase
{
    private readonly IOrganizationRepository _organizationRepository;
    private readonly IOrganizationLoginLookupService? _loginLookupService;

    public GetOrganizationsUseCase(
        IOrganizationRepository organizationRepository,
        IOrganizationLoginLookupService? loginLookupService = null)
    {
        _organizationRepository = organizationRepository ?? throw new ArgumentNullException(nameof(organizationRepository));
        _loginLookupService = loginLookupService;
    }

    public async Task<IEnumerable<OrganizationListItemDto>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var organizations = await _organizationRepository.GetOrganizationsAsync(cancellationToken);

        var mobiles = organizations
            .Where(organization => !string.IsNullOrWhiteSpace(organization.ManagerMobile))
            .Select(organization => organization.ManagerMobile!)
            .ToList();

        var loginStates = _loginLookupService == null || mobiles.Count == 0
            ? new Dictionary<string, ManagerLoginState>(StringComparer.Ordinal)
            : await _loginLookupService.GetManagerLoginStatesAsync(mobiles, cancellationToken);

        return organizations.Select(org =>
        {
            ManagerLoginState? loginState = null;
            if (!string.IsNullOrWhiteSpace(org.ManagerMobile))
            {
                loginStates.TryGetValue(org.ManagerMobile.Trim(), out loginState);
            }

            return new OrganizationListItemDto
            {
                Id = org.Id,
                Name = org.Name,
                Code = org.Code,
                OrganizationType = org.OrganizationType,
                AttendanceMethod = org.AttendanceMethod,
                ManagerFullName = GetManagerFullName(org.ManagerFirstName, org.ManagerLastName),
                ManagerMobile = NormalizePhoneNumber(org.ManagerMobile),
                ManagerUserId = loginState?.UserId,
                IsManagerLoginEnabled = GetOrganizationByIdUseCase.IsLoginEnabled(loginState, org.Id),
                CenterPhone = NormalizePhoneNumber(org.Phone),
                IsActive = org.IsActive,
                DeactivationReason = org.DeactivationReason,
                CreatedAtUtc = org.CreatedAtUtc
            };
        });
    }

    private static string? NormalizePhoneNumber(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
        {
            return null;
        }

        return phone.Trim();
    }

    private static string? GetManagerFullName(string? firstName, string? lastName)
    {
        var trimmedFirstName = firstName?.Trim();
        var trimmedLastName = lastName?.Trim();

        var fullName = $"{trimmedFirstName} {trimmedLastName}".Trim();

        return string.IsNullOrWhiteSpace(fullName) ? null : fullName;
    }
}
