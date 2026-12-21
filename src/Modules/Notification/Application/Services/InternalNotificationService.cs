using AriaHR.Modules.Notification.Application.Repositories;
using AriaHR.Modules.Notification.Domain.Entities;
using AriaHR.Modules.Notification.Domain.Enums;
using NotificationEntity = AriaHR.Modules.Notification.Domain.Entities.Notification;
using AriaHR.Shared.Contracts.Notification;

namespace AriaHR.Modules.Notification.Application.Services;

/// <summary>
/// Persistent internal (in-app) notification delivery that works without an
/// authenticated HTTP user context. Used by background jobs and module services.
/// </summary>
public sealed class InternalNotificationService : IInternalNotificationService
{
    /// <summary>
    /// Neutral system sender used when no explicit sender is supplied.
    /// </summary>
    public static readonly Guid SystemSenderUserId = new("00000000-0000-0000-0000-000000000001");

    private readonly INotificationRepository _notificationRepository;

    public InternalNotificationService(INotificationRepository notificationRepository)
    {
        _notificationRepository = notificationRepository ?? throw new ArgumentNullException(nameof(notificationRepository));
    }

    public async Task<Guid> NotifyAsync(InternalNotificationRequest request, CancellationToken cancellationToken = default)
    {
        if (request == null)
            throw new ArgumentNullException(nameof(request));

        if (string.IsNullOrWhiteSpace(request.Title))
            throw new ArgumentException("عنوان پیام نمی‌تواند خالی باشد.", nameof(request.Title));

        if (string.IsNullOrWhiteSpace(request.Message))
            throw new ArgumentException("متن پیام نمی‌تواند خالی باشد.", nameof(request.Message));

        var recipientIds = (request.RecipientUserIds ?? Array.Empty<Guid>())
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();

        if (recipientIds.Count == 0)
            throw new ArgumentException("حداقل یک گیرنده فعال برای پیام باید مشخص شود.", nameof(request.RecipientUserIds));

        var messageType = ParseMessageType(request.Type);
        var priority = ParsePriority(request.Priority);

        var senderUserId = request.SenderUserId.HasValue && request.SenderUserId.Value != Guid.Empty
            ? request.SenderUserId.Value
            : SystemSenderUserId;

        var notification = new NotificationEntity
        {
            Id = Guid.NewGuid(),
            SenderUserId = senderUserId,
            SenderOrganizationId = request.SenderOrganizationId,
            Title = request.Title.Trim(),
            Message = request.Message.Trim(),
            Type = messageType,
            Priority = priority,
            Status = PublicationStatus.Published,
            RequiresAcknowledgment = false,
            PublishStartAtUtc = request.PublishStartAtUtc ?? DateTime.UtcNow,
            ExpiresAtUtc = request.ExpiresAtUtc,
            RelatedEntityId = request.RelatedEntityId,
            RelatedEntityType = request.RelatedEntityType,
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = senderUserId
        };

        foreach (var recipientId in recipientIds)
        {
            notification.Recipients.Add(new NotificationRecipient
            {
                Id = Guid.NewGuid(),
                NotificationId = notification.Id,
                RecipientUserId = recipientId,
                RecipientOrganizationId = request.SenderOrganizationId,
                IsRead = false,
                IsAcknowledged = false,
                CreatedAtUtc = DateTime.UtcNow,
                CreatedByUserId = senderUserId
            });
        }

        await _notificationRepository.AddAsync(notification, cancellationToken);
        return notification.Id;
    }

    private static MessageType ParseMessageType(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return MessageType.Information;

        if (Enum.TryParse<MessageType>(value, true, out var parsed) && Enum.IsDefined(typeof(MessageType), parsed))
            return parsed;

        return MessageType.Information;
    }

    private static MessagePriority ParsePriority(int value)
    {
        return value switch
        {
            <= 1 => MessagePriority.Normal,
            2 => MessagePriority.High,
            _ => MessagePriority.Urgent
        };
    }
}