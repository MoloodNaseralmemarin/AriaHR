namespace AriaHR.Shared.Contracts.Reporting;

/// <summary>
/// Read-only identity display data exposed by the Identity module for reporting.
/// </summary>
public sealed record IdentityUserDisplayNameData(
    Guid UserId,
    string FirstName,
    string LastName);

public interface IIdentityUserReportingReadService
{
    /// <summary>
    /// Returns display names for the requested user ids. Missing or non-live users are omitted.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, IdentityUserDisplayNameData>> GetUserDisplayNamesByIdsAsync(
        IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken = default);
}
