namespace AriaHR.Modules.Organization.Application.Services;

/// <summary>
/// Read-only view of the Identity module used to tell whether a center manager
/// account exists and can currently sign in. It never exposes credentials.
/// </summary>
public interface IOrganizationLoginLookupService
{
    Task<IReadOnlyDictionary<string, ManagerLoginState>> GetManagerLoginStatesAsync(
        IEnumerable<string> phoneNumbers,
        CancellationToken cancellationToken = default);
}

public sealed record ManagerLoginState(
    Guid UserId,
    Guid? OrganizationId,
    bool IsActive,
    bool HasCenterManagerRole);
