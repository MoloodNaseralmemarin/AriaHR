namespace AriaHR.Shared.Contracts.Notification;

/// <summary>
/// Persistent internal (in-app) notification delivery that does not depend on an
/// authenticated HTTP user context. Used by background jobs and module services.
/// </summary>
public interface IInternalNotificationService
{
    Task<Guid> NotifyAsync(InternalNotificationRequest request, CancellationToken cancellationToken = default);
}

/// <summary>
/// Request payload for an internal notification.
/// </summary>
public sealed class InternalNotificationRequest
{
    public string Title { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;

    /// <summary>
    /// Logical notification type name. Defaults to "Information".
    /// </summary>
    public string Type { get; set; } = "Information";

    /// <summary>
    /// 0 = Low, 1 = Normal, 2 = High, 3 = Urgent (mapped by the implementation).
    /// </summary>
    public int Priority { get; set; } = 1;

    public Guid? SenderUserId { get; set; }

    public Guid? SenderOrganizationId { get; set; }

    public IReadOnlyCollection<Guid> RecipientUserIds { get; set; } = Array.Empty<Guid>();

    public Guid? RelatedEntityId { get; set; }

    public string? RelatedEntityType { get; set; }

    public DateTime? PublishStartAtUtc { get; set; }

    public DateTime? ExpiresAtUtc { get; set; }
}