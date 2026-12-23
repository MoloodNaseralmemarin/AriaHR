namespace AriaHR.Shared.Services;

/// <summary>
/// Cross-module contract used by Identity to expose whether an employee has a pending
/// device replacement request. Implemented in Organization.
/// </summary>
public interface IPendingDeviceReplacementLookupService
{
    Task<bool> HasPendingReplacementAsync(
        Guid organizationId,
        Guid employeeId,
        CancellationToken cancellationToken = default);
}
