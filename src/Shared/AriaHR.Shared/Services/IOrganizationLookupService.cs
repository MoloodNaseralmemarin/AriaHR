namespace AriaHR.Shared.Services;

/// <summary>
/// Read-only organization data used by other modules.
/// Attendance verification is not part of this contract: the verification mode lives on each work location and
/// there is no center-level attendance method that other modules may consult.
/// </summary>
public interface IOrganizationLookupService
{
    Task<string?> GetOrganizationNameByIdAsync(Guid organizationId, CancellationToken cancellationToken = default);
}
