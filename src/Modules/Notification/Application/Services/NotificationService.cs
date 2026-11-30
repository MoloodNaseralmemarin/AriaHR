using AriaHR.Modules.Notification.Application.Contracts;
using AriaHR.Modules.Notification.Application.DTOs;
using AriaHR.Modules.Notification.Application.Repositories;
using AriaHR.Modules.Notification.Application.Services;
using AriaHR.Modules.Notification.Domain.Entities;
using AriaHR.Modules.Notification.Domain.Enums;
using AriaHR.Shared.Services;

namespace AriaHR.Modules.Notification.Application.Services;

public class NotificationService : INotificationService
{
    /// <summary>
    /// Neutral fallback used only when the sender identity cannot be resolved at all.
    /// </summary>
    private const string UnknownUserDisplayName = "کاربر سامانه";

    private readonly INotificationRepository _notificationRepository;
    private readonly ICrossCenterPermissionRepository _crossCenterPermissionRepository;
    private readonly IUserDeviceRepository _userDeviceRepository;
    private readonly ICurrentUserService _currentUserService;
    private readonly INotificationRecipientDirectory _recipientDirectory;

    public NotificationService(
        INotificationRepository notificationRepository,
        ICrossCenterPermissionRepository crossCenterPermissionRepository,
        IUserDeviceRepository userDeviceRepository,
        ICurrentUserService currentUserService,
        INotificationRecipientDirectory recipientDirectory)
    {
        _notificationRepository = notificationRepository;
        _crossCenterPermissionRepository = crossCenterPermissionRepository;
        _userDeviceRepository = userDeviceRepository;
        _currentUserService = currentUserService;
        _recipientDirectory = recipientDirectory;
    }

    public async Task<NotificationDto> CreateNotificationAsync(CreateNotificationRequest request, CancellationToken cancellationToken = default)
    {
        ValidateContent(request.Title, request.Message, request.Type, request.Priority);

        if (request.ExpiresAtUtc.HasValue && request.ExpiresAtUtc.Value <= request.PublishStartAtUtc)
            throw new ArgumentException("تاریخ انقضا باید بعد از تاریخ شروع انتشار باشد.", nameof(request.ExpiresAtUtc));

        var currentUserId = _currentUserService.UserId;
        if (currentUserId == Guid.Empty)
            throw new UnauthorizedAccessException("کاربر معتبر نیست.");

        var isSystemAdmin = _currentUserService.IsInRole("SystemAdmin");
        var isCenterManager = _currentUserService.IsInRole("CenterManager");
        var isEmployee = _currentUserService.IsInRole("Employee");

        if (!isSystemAdmin && !isCenterManager && !isEmployee)
            throw new UnauthorizedAccessException("شما مجاز به ارسال پیام در سامانه نیستید.");

        var senderOrgId = _currentUserService.OrganizationId;
        var organizationIds = NormalizeIds(request.RecipientOrganizationIds);
        if (request.RecipientOrganizationId.HasValue && request.RecipientOrganizationId.Value != Guid.Empty)
            organizationIds.Add(request.RecipientOrganizationId.Value);
        organizationIds = organizationIds.Distinct().ToList();

        var requestedUserIds = NormalizeIds(request.RecipientUserIds);
        var primaryOrganizationId = organizationIds.Count > 0 ? organizationIds[0] : request.RecipientOrganizationId;

        // Authorization checks according to the communication rules.
        if (isSystemAdmin)
        {
            // SystemAdmin may address any active center.
        }
        else if (isCenterManager)
        {
            if (!senderOrgId.HasValue || senderOrgId.Value == Guid.Empty)
                throw new UnauthorizedAccessException("سازمان مدیر مرکز مشخص نیست.");

            if (organizationIds.Count > 1)
                throw new UnauthorizedAccessException("مدیر مرکز تنها مجاز به ارسال پیام به یک مرکز در هر بار است.");

            var destinationOrgId = primaryOrganizationId ?? senderOrgId.Value;
            if (destinationOrgId != senderOrgId.Value)
            {
                var permission = await _crossCenterPermissionRepository.GetActivePermissionAsync(
                    senderOrgId.Value, destinationOrgId, cancellationToken);
                if (permission == null || !permission.IsActive)
                    throw new UnauthorizedAccessException("مجوز ارتباط بین مرکزها توسط مدیر سیستم ثبت نشده است.");
            }
        }
        else if (isEmployee)
        {
            var destinationOrgId = primaryOrganizationId ?? senderOrgId;
            if (destinationOrgId.HasValue && senderOrgId.HasValue && destinationOrgId.Value != senderOrgId.Value)
                throw new UnauthorizedAccessException("کارمند تنها مجاز به ارسال پیام به مدیر مرکز خود است.");
        }

        var resolvedRecipients = await ResolveRecipientsAsync(
            organizationIds,
            requestedUserIds,
            primaryOrganizationId ?? senderOrgId,
            cancellationToken);

        var notification = new Domain.Entities.Notification
        {
            Id = Guid.NewGuid(),
            SenderUserId = currentUserId,
            SenderOrganizationId = senderOrgId,
            Title = request.Title.Trim(),
            Message = request.Message.Trim(),
            Type = request.Type,
            Priority = request.Priority,
            Status = PublicationStatus.Published,
            RequiresAcknowledgment = request.RequiresAcknowledgment,
            PublishStartAtUtc = request.PublishStartAtUtc,
            ExpiresAtUtc = request.ExpiresAtUtc,
            RelatedEntityId = request.RelatedEntityId,
            RelatedEntityType = request.RelatedEntityType,
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = currentUserId
        };

        foreach (var recipient in resolvedRecipients)
        {
            notification.Recipients.Add(BuildRecipient(notification.Id, recipient, currentUserId));
        }

        await _notificationRepository.AddAsync(notification, cancellationToken);

        var senderName = await ResolveDisplayNameAsync(currentUserId, cancellationToken);
        return MapToDto(notification, currentUserId, senderName);
    }

    public async Task<NotificationDto> UpdateNotificationAsync(Guid id, UpdateNotificationRequest request, CancellationToken cancellationToken = default)
    {
        ValidateContent(request.Title, request.Message, request.Type, request.Priority);

        var currentUserId = _currentUserService.UserId;
        if (currentUserId == Guid.Empty)
            throw new UnauthorizedAccessException("کاربر معتبر نیست.");

        var notification = await _notificationRepository.GetByIdAsync(id, cancellationToken);
        if (notification == null)
            throw new KeyNotFoundException("پیام یافت نشد.");

        var isSender = notification.SenderUserId == currentUserId;
        var isSystemAdmin = _currentUserService.IsInRole("SystemAdmin");
        if (!isSender && !isSystemAdmin)
            throw new UnauthorizedAccessException("تنها فرستنده پیام یا مدیر سیستم می‌تواند پیام را ویرایش کند.");

        if (notification.Status == PublicationStatus.Deactivated)
            throw new InvalidOperationException("پیام لغو شده قابل ویرایش نیست.");

        var existingRecipients = await _notificationRepository.GetRecipientsAsync(id, cancellationToken);
        var activeRecipients = existingRecipients.Where(r => !r.IsDeleted).ToList();

        if (activeRecipients.Any(r => r.IsRead || r.IsAcknowledged))
            throw new InvalidOperationException(
                "این پیام توسط حداقل یک گیرنده مشاهده یا تایید شده است و ویرایش آن مجاز نیست.");

        if (request.ExpiresAtUtc.HasValue && request.ExpiresAtUtc.Value <= notification.PublishStartAtUtc)
            throw new ArgumentException("تاریخ انقضا باید بعد از تاریخ شروع انتشار باشد.", nameof(request.ExpiresAtUtc));

        notification.Title = request.Title.Trim();
        notification.Message = request.Message.Trim();
        notification.Type = request.Type;
        notification.Priority = request.Priority;
        notification.RequiresAcknowledgment = request.RequiresAcknowledgment;
        notification.ExpiresAtUtc = request.ExpiresAtUtc;
        notification.UpdatedAtUtc = DateTime.UtcNow;
        notification.UpdatedByUserId = currentUserId;

        await _notificationRepository.UpdateAsync(notification, cancellationToken);

        var organizationIds = NormalizeIds(request.RecipientOrganizationIds);
        var requestedUserIds = NormalizeIds(request.RecipientUserIds);

        if (organizationIds.Count > 0 || requestedUserIds.Count > 0)
        {
            var fallbackOrganizationId = activeRecipients
                .Select(r => r.RecipientOrganizationId)
                .FirstOrDefault(orgId => orgId.HasValue);

            var resolvedRecipients = await ResolveRecipientsAsync(
                organizationIds,
                requestedUserIds,
                fallbackOrganizationId,
                cancellationToken);

            var replacement = resolvedRecipients
                .Select(recipient => BuildRecipient(notification.Id, recipient, currentUserId))
                .ToList();

            await _notificationRepository.ReplaceRecipientsAsync(
                notification.Id,
                replacement,
                currentUserId,
                DateTime.UtcNow,
                cancellationToken);

            var senderName = await ResolveDisplayNameAsync(notification.SenderUserId, cancellationToken);
            var refreshed = await _notificationRepository.GetByIdWithDetailsAsync(notification.Id, cancellationToken);
            return MapToDto(refreshed ?? notification, currentUserId, senderName);
        }

        var summary = await _notificationRepository.GetByIdWithDetailsAsync(notification.Id, cancellationToken);
        var currentSenderName = await ResolveDisplayNameAsync(notification.SenderUserId, cancellationToken);
        return MapToDto(summary ?? notification, currentUserId, currentSenderName);
    }

    public async Task<NotificationDto> CancelNotificationAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUserService.UserId;
        if (currentUserId == Guid.Empty)
            throw new UnauthorizedAccessException("کاربر معتبر نیست.");

        var notification = await _notificationRepository.GetByIdWithDetailsAsync(id, cancellationToken);
        if (notification == null)
            throw new KeyNotFoundException("پیام یافت نشد.");

        var isSender = notification.SenderUserId == currentUserId;
        var isSystemAdmin = _currentUserService.IsInRole("SystemAdmin");
        if (!isSender && !isSystemAdmin)
            throw new UnauthorizedAccessException("تنها فرستنده پیام یا مدیر سیستم می‌تواند پیام را لغو کند.");

        if (notification.Status == PublicationStatus.Deactivated)
            throw new InvalidOperationException("این پیام قبلاً لغو شده است.");

        notification.Status = PublicationStatus.Deactivated;
        notification.UpdatedAtUtc = DateTime.UtcNow;
        notification.UpdatedByUserId = currentUserId;

        await _notificationRepository.UpdateAsync(notification, cancellationToken);

        var senderName = await ResolveDisplayNameAsync(notification.SenderUserId, cancellationToken);
        return MapToDto(notification, currentUserId, senderName);
    }

    public async Task<IReadOnlyList<NotificationDto>> GetActiveInboxAsync(CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUserService.UserId;
        if (currentUserId == Guid.Empty)
            throw new UnauthorizedAccessException("کاربر معتبر نیست.");

        var nowUtc = DateTime.UtcNow;
        var notifications = await _notificationRepository.GetActiveInboxForUserAsync(currentUserId, nowUtc, cancellationToken);

        return await MapListAsync(notifications, currentUserId, cancellationToken);
    }

    public async Task<IReadOnlyList<NotificationDto>> GetHistoryAsync(CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUserService.UserId;
        if (currentUserId == Guid.Empty)
            throw new UnauthorizedAccessException("کاربر معتبر نیست.");

        var notifications = await _notificationRepository.GetHistoryForUserAsync(currentUserId, cancellationToken);

        return await MapListAsync(notifications, currentUserId, cancellationToken);
    }

    public async Task<IReadOnlyList<NotificationDto>> GetSentAsync(CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUserService.UserId;
        if (currentUserId == Guid.Empty)
            throw new UnauthorizedAccessException("کاربر معتبر نیست.");

        var notifications = await _notificationRepository.GetSentByUserAsync(currentUserId, cancellationToken);

        return await MapListAsync(notifications, currentUserId, cancellationToken);
    }

    public async Task<NotificationDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUserService.UserId;
        if (currentUserId == Guid.Empty)
            throw new UnauthorizedAccessException("کاربر معتبر نیست.");

        var notification = await _notificationRepository.GetByIdWithDetailsAsync(id, cancellationToken);
        if (notification == null) return null;

        var isSender = notification.SenderUserId == currentUserId;
        var isRecipient = notification.Recipients.Any(r => r.RecipientUserId == currentUserId);
        var isSystemAdmin = _currentUserService.IsInRole("SystemAdmin");

        if (!isSender && !isRecipient && !isSystemAdmin)
        {
            throw new UnauthorizedAccessException("شما دسترسی به مشاهده این پیام را ندارید.");
        }

        var senderName = await ResolveDisplayNameAsync(notification.SenderUserId, cancellationToken);
        return MapToDto(notification, currentUserId, senderName);
    }

    public async Task<NotificationStatisticsDto> GetStatisticsAsync(CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUserService.UserId;
        if (currentUserId == Guid.Empty)
            throw new UnauthorizedAccessException("کاربر معتبر نیست.");

        var notifications = await _notificationRepository.GetSentByUserAsync(currentUserId, cancellationToken);
        var nowUtc = DateTime.UtcNow;

        var sent = notifications
            .Where(n => n.Status == PublicationStatus.Published && n.PublishStartAtUtc <= nowUtc)
            .ToList();
        var scheduled = notifications
            .Where(n => n.Status == PublicationStatus.Published && n.PublishStartAtUtc > nowUtc)
            .ToList();
        var drafts = notifications.Where(n => n.Status == PublicationStatus.Draft).ToList();
        var cancelled = notifications.Where(n => n.Status == PublicationStatus.Deactivated).ToList();

        var delivered = sent.Where(n => n.Recipients.Any(r => !r.IsDeleted)).ToList();

        return new NotificationStatisticsDto
        {
            SentMessages = sent.Count,
            UnsentMessages = scheduled.Count + drafts.Count,
            ReadMessages = delivered.Count(n => n.Recipients.Where(r => !r.IsDeleted).All(r => r.IsRead)),
            UnreadMessages = delivered.Count(n => n.Recipients.Where(r => !r.IsDeleted).Any(r => !r.IsRead)),
            DraftMessages = drafts.Count,
            ScheduledMessages = scheduled.Count,
            CancelledMessages = cancelled.Count,
            TotalRecipients = delivered.Sum(n => n.Recipients.Count(r => !r.IsDeleted)),
            ReadRecipients = delivered.Sum(n => n.Recipients.Count(r => !r.IsDeleted && r.IsRead)),
            AcknowledgedRecipients = delivered.Sum(n => n.Recipients.Count(r => !r.IsDeleted && r.IsAcknowledged))
        };
    }

    public async Task<int> GetUnreadCountAsync(CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUserService.UserId;
        if (currentUserId == Guid.Empty)
            throw new UnauthorizedAccessException("کاربر معتبر نیست.");

        return await _notificationRepository.CountUnreadForUserAsync(currentUserId, DateTime.UtcNow, cancellationToken);
    }

    public async Task MarkAsReadAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUserService.UserId;
        if (currentUserId == Guid.Empty)
            throw new UnauthorizedAccessException("کاربر معتبر نیست.");

        var recipient = await _notificationRepository.GetRecipientAsync(id, currentUserId, cancellationToken);
        if (recipient == null)
            throw new KeyNotFoundException("گیرنده برای این پیام یافت نشد.");

        if (!recipient.IsRead)
        {
            recipient.IsRead = true;
            recipient.ReadAtUtc = DateTime.UtcNow;
            recipient.UpdatedAtUtc = DateTime.UtcNow;
            recipient.UpdatedByUserId = currentUserId;

            await _notificationRepository.UpdateRecipientAsync(recipient, cancellationToken);
        }
    }

    public async Task AcknowledgeAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUserService.UserId;
        if (currentUserId == Guid.Empty)
            throw new UnauthorizedAccessException("کاربر معتبر نیست.");

        var notification = await _notificationRepository.GetByIdAsync(id, cancellationToken);
        if (notification == null)
            throw new KeyNotFoundException("پیام یافت نشد.");

        if (!notification.RequiresAcknowledgment)
            throw new InvalidOperationException("این پیام نیازمند تایید رسمی دریافت نیست.");

        var recipient = await _notificationRepository.GetRecipientAsync(id, currentUserId, cancellationToken);
        if (recipient == null)
            throw new KeyNotFoundException("شما گیرنده این پیام نیستید و امکان تایید دریافت را ندارید.");

        if (!recipient.IsAcknowledged)
        {
            recipient.IsAcknowledged = true;
            recipient.AcknowledgedAtUtc = DateTime.UtcNow;
            if (!recipient.IsRead)
            {
                recipient.IsRead = true;
                recipient.ReadAtUtc = DateTime.UtcNow;
            }
            recipient.UpdatedAtUtc = DateTime.UtcNow;
            recipient.UpdatedByUserId = currentUserId;

            await _notificationRepository.UpdateRecipientAsync(recipient, cancellationToken);
        }
    }

    public async Task UpdatePublicationStatusAsync(Guid id, UpdatePublicationStatusRequest request, CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(typeof(PublicationStatus), request.Status))
            throw new ArgumentException("وضعیت انتشار معتبر نیست.", nameof(request.Status));

        var currentUserId = _currentUserService.UserId;
        var notification = await _notificationRepository.GetByIdAsync(id, cancellationToken);
        if (notification == null)
            throw new KeyNotFoundException("پیام یافت نشد.");

        var isSender = notification.SenderUserId == currentUserId;
        var isSystemAdmin = _currentUserService.IsInRole("SystemAdmin");

        if (!isSender && !isSystemAdmin)
            throw new UnauthorizedAccessException("تنها فرستنده پیام یا مدیر سیستم می‌تواند وضعیت انتشار پیام را تغییر دهد.");

        notification.Status = request.Status;
        notification.UpdatedAtUtc = DateTime.UtcNow;
        notification.UpdatedByUserId = currentUserId;

        await _notificationRepository.UpdateAsync(notification, cancellationToken);
    }

    public async Task<NotificationReplyDto> CreateReplyAsync(Guid notificationId, CreateReplyRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Content))
            throw new ArgumentException("متن پاسخ نمی‌تواند خالی باشد.", nameof(request.Content));

        var currentUserId = _currentUserService.UserId;
        if (currentUserId == Guid.Empty)
            throw new UnauthorizedAccessException("کاربر معتبر نیست.");

        var notification = await _notificationRepository.GetByIdWithDetailsAsync(notificationId, cancellationToken);
        if (notification == null)
            throw new KeyNotFoundException("پیام یافت نشد.");

        var isSender = notification.SenderUserId == currentUserId;
        var isTargetRecipient = notification.Recipients.Any(r => r.RecipientUserId == currentUserId);

        var threadRecipientUserId = Guid.Empty;
        if (isSender)
        {
            if (request.TargetRecipientUserId == Guid.Empty)
                throw new ArgumentException("گیرنده هدف پاسخ باید مشخص شود.", nameof(request.TargetRecipientUserId));

            if (!notification.Recipients.Any(r => r.RecipientUserId == request.TargetRecipientUserId))
                throw new ArgumentException("کاربر مشخص شده گیرنده این پیام نیست.", nameof(request.TargetRecipientUserId));

            threadRecipientUserId = request.TargetRecipientUserId;
        }
        else if (isTargetRecipient)
        {
            threadRecipientUserId = currentUserId;
        }
        else
        {
            throw new UnauthorizedAccessException("شما مجاز به ثبت پاسخ در این گفتگو نیستید.");
        }

        var reply = new NotificationReply
        {
            Id = Guid.NewGuid(),
            NotificationId = notificationId,
            RecipientUserId = threadRecipientUserId,
            SenderUserId = currentUserId,
            Content = request.Content.Trim(),
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = currentUserId
        };

        await _notificationRepository.AddReplyAsync(reply, cancellationToken);

        return new NotificationReplyDto
        {
            Id = reply.Id,
            NotificationId = reply.NotificationId,
            RecipientUserId = reply.RecipientUserId,
            SenderUserId = reply.SenderUserId,
            Content = reply.Content,
            CreatedAtUtc = reply.CreatedAtUtc
        };
    }

    public async Task<IReadOnlyList<NotificationReplyDto>> GetRepliesForThreadAsync(Guid notificationId, Guid targetRecipientUserId, CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUserService.UserId;
        if (currentUserId == Guid.Empty)
            throw new UnauthorizedAccessException("کاربر معتبر نیست.");

        var notification = await _notificationRepository.GetByIdWithDetailsAsync(notificationId, cancellationToken);
        if (notification == null)
            throw new KeyNotFoundException("پیام یافت نشد.");

        var isSender = notification.SenderUserId == currentUserId;

        Guid threadRecipientUserId;
        if (isSender)
        {
            threadRecipientUserId = targetRecipientUserId != Guid.Empty ? targetRecipientUserId : currentUserId;
        }
        else
        {
            threadRecipientUserId = currentUserId;
        }

        var replies = await _notificationRepository.GetRepliesForThreadAsync(notificationId, threadRecipientUserId, cancellationToken);

        return replies.Select(r => new NotificationReplyDto
        {
            Id = r.Id,
            NotificationId = r.NotificationId,
            RecipientUserId = r.RecipientUserId,
            SenderUserId = r.SenderUserId,
            Content = r.Content,
            CreatedAtUtc = r.CreatedAtUtc
        }).ToList();
    }

    public async Task<IReadOnlyList<NotificationRecipientDto>> GetRecipientsForNotificationAsync(Guid notificationId, CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUserService.UserId;
        var notification = await _notificationRepository.GetByIdAsync(notificationId, cancellationToken);
        if (notification == null)
            throw new KeyNotFoundException("پیام یافت نشد.");

        var isSender = notification.SenderUserId == currentUserId;
        var isSystemAdmin = _currentUserService.IsInRole("SystemAdmin");

        if (!isSender && !isSystemAdmin)
            throw new UnauthorizedAccessException("تنها فرستنده پیام یا مدیر سیستم می‌تواند وضعیت گیرندگان را مشاهده کند.");

        var recipients = await _notificationRepository.GetRecipientsAsync(notificationId, cancellationToken);
        var userIds = recipients.Select(r => r.RecipientUserId).Distinct().ToList();
        var organizationIds = recipients
            .Where(r => r.RecipientOrganizationId.HasValue)
            .Select(r => r.RecipientOrganizationId!.Value)
            .Distinct()
            .ToList();

        var profiles = await _recipientDirectory.GetUserProfilesAsync(userIds, cancellationToken);
        var organizations = await _recipientDirectory.GetOrganizationsAsync(organizationIds, cancellationToken);

        return recipients.Select(r =>
        {
            var profile = profiles.TryGetValue(r.RecipientUserId, out var foundProfile) ? foundProfile : null;
            string? organizationName = null;
            if (r.RecipientOrganizationId.HasValue
                && organizations.TryGetValue(r.RecipientOrganizationId.Value, out var organization))
            {
                organizationName = organization.Name;
            }

            return new NotificationRecipientDto
            {
                Id = r.Id,
                NotificationId = r.NotificationId,
                RecipientUserId = r.RecipientUserId,
                RecipientName = string.IsNullOrWhiteSpace(profile?.DisplayName)
                    ? UnknownUserDisplayName
                    : profile!.DisplayName,
                RecipientOrganizationId = r.RecipientOrganizationId,
                RecipientOrganizationName = organizationName,
                IsRead = r.IsRead,
                ReadAtUtc = r.ReadAtUtc,
                IsAcknowledged = r.IsAcknowledged,
                AcknowledgedAtUtc = r.AcknowledgedAtUtc
            };
        }).ToList();
    }

    public async Task<CrossCenterPermissionDto> GrantCrossCenterPermissionAsync(GrantCrossCenterPermissionRequest request, CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.IsInRole("SystemAdmin"))
            throw new UnauthorizedAccessException("تنها مدیر سیستم مجاز به اعطای مجوزهای بین مرکز است.");

        if (request.SourceOrganizationId == Guid.Empty || request.DestinationOrganizationId == Guid.Empty)
            throw new ArgumentException("شناسه سازمان مبدا و مقصد معتبر نیست.");

        if (request.SourceOrganizationId == request.DestinationOrganizationId)
            throw new ArgumentException("سازمان مبدا و مقصد نمی‌توانند یکسان باشند.");

        var currentUserId = _currentUserService.UserId;

        var existing = await _crossCenterPermissionRepository.GetActivePermissionAsync(request.SourceOrganizationId, request.DestinationOrganizationId, cancellationToken);
        if (existing != null)
        {
            existing.IsActive = true;
            existing.UpdatedAtUtc = DateTime.UtcNow;
            existing.UpdatedByUserId = currentUserId;
            await _crossCenterPermissionRepository.UpdateAsync(existing, cancellationToken);

            return MapCrossCenterPermissionToDto(existing);
        }

        var permission = new CrossCenterPermission
        {
            Id = Guid.NewGuid(),
            SourceOrganizationId = request.SourceOrganizationId,
            DestinationOrganizationId = request.DestinationOrganizationId,
            GrantedByUserId = currentUserId,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = currentUserId
        };

        await _crossCenterPermissionRepository.AddAsync(permission, cancellationToken);

        return MapCrossCenterPermissionToDto(permission);
    }

    public async Task RevokeCrossCenterPermissionAsync(Guid permissionId, CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.IsInRole("SystemAdmin"))
            throw new UnauthorizedAccessException("تنها مدیر سیستم مجاز به لغو مجوزهای بین مرکز است.");

        var permission = await _crossCenterPermissionRepository.GetByIdAsync(permissionId, cancellationToken);
        if (permission == null)
            throw new KeyNotFoundException("مجوز یافت نشد.");

        permission.IsActive = false;
        permission.UpdatedAtUtc = DateTime.UtcNow;
        permission.UpdatedByUserId = _currentUserService.UserId;

        await _crossCenterPermissionRepository.UpdateAsync(permission, cancellationToken);
    }

    public async Task<IReadOnlyList<CrossCenterPermissionDto>> GetCrossCenterPermissionsAsync(CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.IsInRole("SystemAdmin"))
            throw new UnauthorizedAccessException("تنها مدیر سیستم مجاز به مشاهده مجوزهای بین مرکز است.");

        var permissions = await _crossCenterPermissionRepository.GetAllAsync(cancellationToken);
        return permissions.Select(MapCrossCenterPermissionToDto).ToList();
    }

    public async Task RegisterDeviceAsync(RegisterDeviceRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.DeviceToken))
            throw new ArgumentException("توکن دستگاه نمی‌تواند خالی باشد.", nameof(request.DeviceToken));

        var currentUserId = _currentUserService.UserId;
        var currentOrgId = _currentUserService.OrganizationId ?? Guid.Empty;

        var existing = await _userDeviceRepository.GetByDeviceTokenAsync(request.DeviceToken, cancellationToken);
        if (existing != null)
        {
            existing.UserId = currentUserId;
            existing.OrganizationId = currentOrgId;
            existing.DeviceType = request.DeviceType;
            existing.IsActive = true;
            existing.LastActiveDate = DateTime.UtcNow;
            existing.UpdatedAtUtc = DateTime.UtcNow;
            existing.UpdatedByUserId = currentUserId;

            await _userDeviceRepository.UpdateAsync(existing, cancellationToken);
        }
        else
        {
            var device = new UserDevice
            {
                Id = Guid.NewGuid(),
                OrganizationId = currentOrgId,
                UserId = currentUserId,
                DeviceToken = request.DeviceToken,
                DeviceType = request.DeviceType,
                IsActive = true,
                LastActiveDate = DateTime.UtcNow,
                CreatedAtUtc = DateTime.UtcNow,
                CreatedByUserId = currentUserId
            };

            await _userDeviceRepository.AddAsync(device, cancellationToken);
        }
    }

    public async Task UnregisterDeviceAsync(string deviceToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(deviceToken))
            throw new ArgumentException("توکن دستگاه نمی‌تواند خالی باشد.", nameof(deviceToken));

        var device = await _userDeviceRepository.GetByDeviceTokenAsync(deviceToken, cancellationToken);
        if (device != null)
        {
            device.IsActive = false;
            device.UpdatedAtUtc = DateTime.UtcNow;
            device.UpdatedByUserId = _currentUserService.UserId;

            await _userDeviceRepository.UpdateAsync(device, cancellationToken);
        }
    }

    private static void ValidateContent(string title, string message, MessageType type, MessagePriority priority)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("عنوان پیام نمی‌تواند خالی باشد.", nameof(title));

        if (string.IsNullOrWhiteSpace(message))
            throw new ArgumentException("متن پیام نمی‌تواند خالی باشد.", nameof(message));

        if (!Enum.IsDefined(typeof(MessageType), type))
            throw new ArgumentException("نوع پیام معتبر نیست.", nameof(type));

        if (!Enum.IsDefined(typeof(MessagePriority), priority))
            throw new ArgumentException("اولویت پیام معتبر نیست.", nameof(priority));
    }

    private async Task<IReadOnlyList<ResolvedRecipient>> ResolveRecipientsAsync(
        IReadOnlyCollection<Guid> organizationIds,
        IReadOnlyCollection<Guid> recipientUserIds,
        Guid? fallbackOrganizationId,
        CancellationToken cancellationToken)
    {
        var resolved = new Dictionary<Guid, Guid?>();

        if (organizationIds.Count > 0)
        {
            var organizations = await _recipientDirectory.GetOrganizationsAsync(organizationIds, cancellationToken);

            foreach (var organizationId in organizationIds)
            {
                if (!organizations.TryGetValue(organizationId, out var organization))
                    throw new ArgumentException("مرکز گیرنده انتخابی یافت نشد یا حذف شده است.");

                if (!organization.IsActive)
                    throw new ArgumentException($"مرکز «{organization.Name}» غیرفعال است و قابل انتخاب نیست.");

                if (organization.ActiveManagerUserIds.Count == 0)
                    throw new ArgumentException($"برای مرکز «{organization.Name}» مدیر فعالی ثبت نشده است.");

                foreach (var managerUserId in organization.ActiveManagerUserIds)
                {
                    resolved[managerUserId] = organizationId;
                }
            }
        }

        if (recipientUserIds.Count > 0)
        {
            var profiles = await _recipientDirectory.GetUserProfilesAsync(recipientUserIds, cancellationToken);

            foreach (var userId in recipientUserIds)
            {
                if (!profiles.TryGetValue(userId, out var profile))
                    throw new ArgumentException("گیرنده انتخابی در سامانه یافت نشد یا حذف شده است.");

                if (!profile.IsActive)
                    throw new ArgumentException("گیرنده انتخابی غیرفعال است و قابل انتخاب نیست.");

                if (!resolved.ContainsKey(userId))
                    resolved[userId] = profile.OrganizationId ?? fallbackOrganizationId;
            }
        }

        if (resolved.Count == 0)
            throw new ArgumentException("حداقل یک گیرنده فعال برای پیام باید مشخص شود.");

        return resolved
            .Select(pair => new ResolvedRecipient(pair.Key, pair.Value))
            .ToList();
    }

    private static NotificationRecipient BuildRecipient(Guid notificationId, ResolvedRecipient recipient, Guid createdByUserId)
    {
        return new NotificationRecipient
        {
            Id = Guid.NewGuid(),
            NotificationId = notificationId,
            RecipientUserId = recipient.UserId,
            RecipientOrganizationId = recipient.OrganizationId,
            IsRead = false,
            IsAcknowledged = false,
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = createdByUserId
        };
    }

    private static List<Guid> NormalizeIds(IEnumerable<Guid>? ids)
    {
        return ids == null
            ? new List<Guid>()
            : ids.Where(id => id != Guid.Empty).Distinct().ToList();
    }

    private async Task<string> ResolveDisplayNameAsync(Guid userId, CancellationToken cancellationToken)
    {
        var profiles = await _recipientDirectory.GetUserProfilesAsync(new[] { userId }, cancellationToken);
        if (profiles.TryGetValue(userId, out var profile) && !string.IsNullOrWhiteSpace(profile.DisplayName))
            return profile.DisplayName;

        return UnknownUserDisplayName;
    }

    private async Task<IReadOnlyList<NotificationDto>> MapListAsync(
        IReadOnlyList<Domain.Entities.Notification> notifications,
        Guid currentUserId,
        CancellationToken cancellationToken)
    {
        if (notifications.Count == 0)
            return Array.Empty<NotificationDto>();

        var senderIds = notifications.Select(n => n.SenderUserId).Distinct().ToList();
        var profiles = await _recipientDirectory.GetUserProfilesAsync(senderIds, cancellationToken);

        return notifications.Select(notification =>
        {
            var senderName = profiles.TryGetValue(notification.SenderUserId, out var profile)
                             && !string.IsNullOrWhiteSpace(profile.DisplayName)
                ? profile.DisplayName
                : UnknownUserDisplayName;

            return MapToDto(notification, currentUserId, senderName);
        }).ToList();
    }

    private static NotificationDto MapToDto(
        Domain.Entities.Notification notification,
        Guid currentUserId,
        string senderName)
    {
        var recipientRecord = notification.Recipients.FirstOrDefault(r => r.RecipientUserId == currentUserId);
        var activeRecipients = notification.Recipients.Where(r => !r.IsDeleted).ToList();

        return new NotificationDto
        {
            Id = notification.Id,
            SenderUserId = notification.SenderUserId,
            SenderName = senderName,
            SenderOrganizationId = notification.SenderOrganizationId,
            Title = notification.Title,
            Message = notification.Message,
            Type = notification.Type,
            Priority = notification.Priority,
            Status = notification.Status,
            RequiresAcknowledgment = notification.RequiresAcknowledgment,
            PublishStartAtUtc = notification.PublishStartAtUtc,
            ExpiresAtUtc = notification.ExpiresAtUtc,
            IsRead = recipientRecord?.IsRead,
            ReadAtUtc = recipientRecord?.ReadAtUtc,
            IsAcknowledged = recipientRecord?.IsAcknowledged,
            AcknowledgedAtUtc = recipientRecord?.AcknowledgedAtUtc,
            RecipientCount = activeRecipients.Count,
            ReadCount = activeRecipients.Count(r => r.IsRead),
            AcknowledgedCount = activeRecipients.Count(r => r.IsAcknowledged),
            CreatedAtUtc = notification.CreatedAtUtc
        };
    }

    private static CrossCenterPermissionDto MapCrossCenterPermissionToDto(CrossCenterPermission permission)
    {
        return new CrossCenterPermissionDto
        {
            Id = permission.Id,
            SourceOrganizationId = permission.SourceOrganizationId,
            DestinationOrganizationId = permission.DestinationOrganizationId,
            GrantedByUserId = permission.GrantedByUserId,
            IsActive = permission.IsActive,
            CreatedAtUtc = permission.CreatedAtUtc
        };
    }

    private sealed record ResolvedRecipient(Guid UserId, Guid? OrganizationId);
}
