namespace AriaHR.Modules.Notification.Application.Contracts;

/// <summary>
/// Read-only directory used by the Notification module to resolve the centers
/// selected by the sender into their authorized recipient users, and to return
/// real display names. Implemented in Infrastructure.
/// </summary>
public interface INotificationRecipientDirectory
{
    Task<IReadOnlyDictionary<Guid, NotificationOrganizationInfo>> GetOrganizationsAsync(
        IReadOnlyCollection<Guid> organizationIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, NotificationRecipientProfile>> GetUserProfilesAsync(
        IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken = default);
}

public sealed record NotificationOrganizationInfo(
    Guid OrganizationId,
    string Name,
    bool IsActive,
    IReadOnlyList<Guid> ActiveManagerUserIds);

public sealed record NotificationRecipientProfile(
    Guid UserId,
    string DisplayName,
    Guid? OrganizationId,
    bool IsActive);
