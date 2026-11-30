using AriaHR.Modules.Notification.Domain.Enums;

namespace AriaHR.Modules.Notification.Application.DTOs;

public class CreateNotificationRequest
{
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public MessageType Type { get; set; } = MessageType.Information;
    public MessagePriority Priority { get; set; } = MessagePriority.Normal;
    public bool RequiresAcknowledgment { get; set; }
    public DateTime PublishStartAtUtc { get; set; }
    public DateTime? ExpiresAtUtc { get; set; }
    public List<Guid> RecipientUserIds { get; set; } = new();

    /// <summary>
    /// Selected recipient centers. Each organization is resolved to its active
    /// CenterManager users on the server; organization identifiers are never
    /// persisted as user identifiers.
    /// </summary>
    public List<Guid> RecipientOrganizationIds { get; set; } = new();

    /// <summary>
    /// Legacy single-organization field, kept for backwards compatibility.
    /// </summary>
    public Guid? RecipientOrganizationId { get; set; }

    public Guid? RelatedEntityId { get; set; }
    public string? RelatedEntityType { get; set; }
}

public class UpdateNotificationRequest
{
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public MessageType Type { get; set; } = MessageType.Information;
    public MessagePriority Priority { get; set; } = MessagePriority.Normal;
    public bool RequiresAcknowledgment { get; set; }
    public DateTime? ExpiresAtUtc { get; set; }

    /// <summary>
    /// When both recipient collections are empty the existing recipients are kept.
    /// Recipients may only be replaced while no recipient has read or acknowledged the message.
    /// </summary>
    public List<Guid> RecipientOrganizationIds { get; set; } = new();

    public List<Guid> RecipientUserIds { get; set; } = new();
}

public class NotificationDto
{
    public Guid Id { get; set; }
    public Guid SenderUserId { get; set; }
    public string SenderName { get; set; } = string.Empty;
    public Guid? SenderOrganizationId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public MessageType Type { get; set; }
    public MessagePriority Priority { get; set; }
    public PublicationStatus Status { get; set; }
    public bool RequiresAcknowledgment { get; set; }
    public DateTime PublishStartAtUtc { get; set; }
    public DateTime? ExpiresAtUtc { get; set; }
    public bool? IsRead { get; set; }
    public DateTime? ReadAtUtc { get; set; }
    public bool? IsAcknowledged { get; set; }
    public DateTime? AcknowledgedAtUtc { get; set; }
    public int RecipientCount { get; set; }
    public int ReadCount { get; set; }
    public int AcknowledgedCount { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public class NotificationRecipientDto
{
    public Guid Id { get; set; }
    public Guid NotificationId { get; set; }
    public Guid RecipientUserId { get; set; }
    public string RecipientName { get; set; } = string.Empty;
    public Guid? RecipientOrganizationId { get; set; }
    public string? RecipientOrganizationName { get; set; }
    public bool IsRead { get; set; }
    public DateTime? ReadAtUtc { get; set; }
    public bool IsAcknowledged { get; set; }
    public DateTime? AcknowledgedAtUtc { get; set; }
}

public class NotificationStatisticsDto
{
    /// <summary>Published messages whose publication time has been reached.</summary>
    public int SentMessages { get; set; }

    /// <summary>Messages not delivered yet: scheduled (future publication) plus drafts.</summary>
    public int UnsentMessages { get; set; }

    /// <summary>Sent messages read by every recipient.</summary>
    public int ReadMessages { get; set; }

    /// <summary>Sent messages with at least one recipient who has not read them.</summary>
    public int UnreadMessages { get; set; }

    public int DraftMessages { get; set; }
    public int ScheduledMessages { get; set; }
    public int CancelledMessages { get; set; }
    public int TotalRecipients { get; set; }
    public int ReadRecipients { get; set; }
    public int AcknowledgedRecipients { get; set; }
}

public class UnreadCountResponse
{
    public int UnreadCount { get; set; }
}

public class CreateReplyRequest
{
    public Guid TargetRecipientUserId { get; set; }
    public string Content { get; set; } = string.Empty;
}

public class NotificationReplyDto
{
    public Guid Id { get; set; }
    public Guid NotificationId { get; set; }
    public Guid RecipientUserId { get; set; }
    public Guid SenderUserId { get; set; }
    public string Content { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
}

public class UpdatePublicationStatusRequest
{
    public PublicationStatus Status { get; set; }
}

public class GrantCrossCenterPermissionRequest
{
    public Guid SourceOrganizationId { get; set; }
    public Guid DestinationOrganizationId { get; set; }
}

public class CrossCenterPermissionDto
{
    public Guid Id { get; set; }
    public Guid SourceOrganizationId { get; set; }
    public Guid DestinationOrganizationId { get; set; }
    public Guid GrantedByUserId { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public class RegisterDeviceRequest
{
    public string DeviceToken { get; set; } = string.Empty;
    public string DeviceType { get; set; } = string.Empty;
}

public class UserDeviceDto
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string DeviceToken { get; set; } = string.Empty;
    public string DeviceType { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime LastActiveDate { get; set; }
}
