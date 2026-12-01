using AriaHR.Modules.Notification.Application.Contracts;
using AriaHR.Modules.Notification.Application.DTOs;
using AriaHR.Modules.Notification.Application.Repositories;
using AriaHR.Modules.Notification.Application.Services;
using AriaHR.Modules.Notification.Domain.Entities;
using AriaHR.Modules.Notification.Domain.Enums;
using AriaHR.Shared.Services;
using Moq;
using Xunit;

namespace AriaHR.Modules.Notification.Tests;

public class NotificationServiceTests
{
    private readonly Mock<INotificationRepository> _notificationRepoMock = new();
    private readonly Mock<ICrossCenterPermissionRepository> _permissionRepoMock = new();
    private readonly Mock<IUserDeviceRepository> _deviceRepoMock = new();
    private readonly Mock<ICurrentUserService> _currentUserServiceMock = new();
    private readonly Mock<INotificationRecipientDirectory> _recipientDirectoryMock = new();

    private readonly Dictionary<Guid, NotificationOrganizationInfo> _organizations = new();
    private readonly Dictionary<Guid, NotificationRecipientProfile> _profiles = new();

    public NotificationServiceTests()
    {
        _recipientDirectoryMock
            .Setup(d => d.GetOrganizationsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyCollection<Guid> ids, CancellationToken _) =>
                ids.Distinct().Where(_organizations.ContainsKey).ToDictionary(id => id, id => _organizations[id]));

        _recipientDirectoryMock
            .Setup(d => d.GetUserProfilesAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyCollection<Guid> ids, CancellationToken _) =>
                ids.Distinct().ToDictionary(
                    id => id,
                    id => _profiles.TryGetValue(id, out var profile)
                        ? profile
                        : new NotificationRecipientProfile(id, $"کاربر {id.ToString()[..4]}", null, true)));
    }

    private NotificationService CreateService()
    {
        return new NotificationService(
            _notificationRepoMock.Object,
            _permissionRepoMock.Object,
            _deviceRepoMock.Object,
            _currentUserServiceMock.Object,
            _recipientDirectoryMock.Object);
    }

    private void GivenOrganization(Guid id, string name, bool isActive, params Guid[] managerUserIds)
    {
        _organizations[id] = new NotificationOrganizationInfo(id, name, isActive, managerUserIds);
    }

    private void GivenUser(Guid id, string displayName, Guid? organizationId = null, bool isActive = true)
    {
        _profiles[id] = new NotificationRecipientProfile(id, displayName, organizationId, isActive);
    }

    private static CreateNotificationRequest CreateRequest(params Guid[] recipientOrganizationIds)
    {
        return new CreateNotificationRequest
        {
            Title = "اطلاعیه سراسری",
            Message = "متن اطلاعیه سراسری",
            Type = MessageType.Information,
            Priority = MessagePriority.Normal,
            PublishStartAtUtc = DateTime.UtcNow,
            RecipientOrganizationIds = recipientOrganizationIds.ToList()
        };
    }

    [Fact]
    public async Task CreateNotification_InvalidEnumValues_ThrowsArgumentException()
    {
        var service = CreateService();
        var request = new CreateNotificationRequest
        {
            Title = "Test",
            Message = "Test Message",
            Type = (MessageType)999,
            Priority = MessagePriority.Normal,
            RecipientUserIds = new List<Guid> { Guid.NewGuid() }
        };

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => service.CreateNotificationAsync(request));
        Assert.Contains("نوع پیام معتبر نیست", ex.Message);
    }

    [Fact]
    public async Task CreateNotification_InvalidExpirationDate_ThrowsArgumentException()
    {
        var service = CreateService();
        var now = DateTime.UtcNow;
        var request = new CreateNotificationRequest
        {
            Title = "Test",
            Message = "Test Message",
            Type = MessageType.Information,
            Priority = MessagePriority.Normal,
            PublishStartAtUtc = now,
            ExpiresAtUtc = now.AddMinutes(-5),
            RecipientUserIds = new List<Guid> { Guid.NewGuid() }
        };

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => service.CreateNotificationAsync(request));
        Assert.Contains("تاریخ انقضا باید بعد از تاریخ شروع انتشار باشد", ex.Message);
    }

    [Fact]
    public async Task CreateNotification_WithMultipleOrganizations_ResolvesManagersAndPersistsOrganizationRelations()
    {
        var senderId = Guid.NewGuid();
        var orgA = Guid.NewGuid();
        var orgB = Guid.NewGuid();
        var managerA1 = Guid.NewGuid();
        var managerA2 = Guid.NewGuid();
        var managerB = Guid.NewGuid();

        _currentUserServiceMock.Setup(s => s.UserId).Returns(senderId);
        _currentUserServiceMock.Setup(s => s.IsInRole("SystemAdmin")).Returns(true);
        GivenUser(senderId, "مدیر سامانه");
        GivenOrganization(orgA, "مرکز الف", true, managerA1, managerA2);
        GivenOrganization(orgB, "مرکز ب", true, managerB);

        Domain.Entities.Notification? persisted = null;
        _notificationRepoMock
            .Setup(r => r.AddAsync(It.IsAny<Domain.Entities.Notification>(), It.IsAny<CancellationToken>()))
            .Callback<Domain.Entities.Notification, CancellationToken>((notification, _) => persisted = notification)
            .Returns(Task.CompletedTask);

        var service = CreateService();
        var result = await service.CreateNotificationAsync(CreateRequest(orgA, orgB));

        Assert.NotNull(persisted);
        Assert.Equal(3, persisted!.Recipients.Count);
        Assert.Equal(3, result.RecipientCount);
        Assert.Equal("مدیر سامانه", result.SenderName);
        Assert.Equal(senderId, result.SenderUserId);
        Assert.Equal(PublicationStatus.Published, result.Status);

        Assert.DoesNotContain(persisted.Recipients, r => r.RecipientUserId == orgA || r.RecipientUserId == orgB);
        Assert.All(persisted.Recipients.Where(r => r.RecipientUserId != managerB), r => Assert.Equal(orgA, r.RecipientOrganizationId));
        Assert.Equal(orgB, persisted.Recipients.Single(r => r.RecipientUserId == managerB).RecipientOrganizationId);
    }

    [Fact]
    public async Task CreateNotification_WithInactiveOrganization_ThrowsArgumentException()
    {
        var senderId = Guid.NewGuid();
        var inactiveOrg = Guid.NewGuid();

        _currentUserServiceMock.Setup(s => s.UserId).Returns(senderId);
        _currentUserServiceMock.Setup(s => s.IsInRole("SystemAdmin")).Returns(true);
        GivenUser(senderId, "مدیر سامانه");
        GivenOrganization(inactiveOrg, "مرکز غیرفعال", false, Guid.NewGuid());

        var service = CreateService();
        var ex = await Assert.ThrowsAsync<ArgumentException>(() => service.CreateNotificationAsync(CreateRequest(inactiveOrg)));

        Assert.Contains("غیرفعال است", ex.Message);
        _notificationRepoMock.Verify(r => r.AddAsync(It.IsAny<Domain.Entities.Notification>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateNotification_WithOrganizationWithoutActiveManager_ThrowsArgumentException()
    {
        var senderId = Guid.NewGuid();
        var emptyOrg = Guid.NewGuid();

        _currentUserServiceMock.Setup(s => s.UserId).Returns(senderId);
        _currentUserServiceMock.Setup(s => s.IsInRole("SystemAdmin")).Returns(true);
        GivenUser(senderId, "مدیر سامانه");
        GivenOrganization(emptyOrg, "مرکز بدون مدیر", true);

        var service = CreateService();
        var ex = await Assert.ThrowsAsync<ArgumentException>(() => service.CreateNotificationAsync(CreateRequest(emptyOrg)));

        Assert.Contains("مدیر فعالی ثبت نشده است", ex.Message);
    }

    [Fact]
    public async Task CreateNotification_WithDeletedOrUnknownOrganization_ThrowsArgumentException()
    {
        var senderId = Guid.NewGuid();
        _currentUserServiceMock.Setup(s => s.UserId).Returns(senderId);
        _currentUserServiceMock.Setup(s => s.IsInRole("SystemAdmin")).Returns(true);
        GivenUser(senderId, "مدیر سامانه");

        var service = CreateService();
        var ex = await Assert.ThrowsAsync<ArgumentException>(() => service.CreateNotificationAsync(CreateRequest(Guid.NewGuid())));

        Assert.Contains("یافت نشد", ex.Message);
    }

    [Fact]
    public async Task CreateNotification_CenterManagerCrossCenter_WithoutPermission_ThrowsUnauthorizedAccessException()
    {
        var senderUserId = Guid.NewGuid();
        var senderOrgId = Guid.NewGuid();
        var destOrgId = Guid.NewGuid();

        _currentUserServiceMock.Setup(s => s.UserId).Returns(senderUserId);
        _currentUserServiceMock.Setup(s => s.OrganizationId).Returns(senderOrgId);
        _currentUserServiceMock.Setup(s => s.IsInRole("CenterManager")).Returns(true);

        _permissionRepoMock.Setup(p => p.GetActivePermissionAsync(senderOrgId, destOrgId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((CrossCenterPermission?)null);

        var service = CreateService();
        var request = new CreateNotificationRequest
        {
            Title = "Cross Center",
            Message = "Hello Org 2",
            Type = MessageType.Information,
            Priority = MessagePriority.Normal,
            PublishStartAtUtc = DateTime.UtcNow,
            RecipientOrganizationId = destOrgId,
            RecipientUserIds = new List<Guid> { Guid.NewGuid() }
        };

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.CreateNotificationAsync(request));
        Assert.Contains("مجوز ارتباط بین مرکزها", ex.Message);
    }

    [Fact]
    public async Task CreateNotification_CenterManagerCrossCenter_WithActivePermission_Succeeds()
    {
        var senderUserId = Guid.NewGuid();
        var senderOrgId = Guid.NewGuid();
        var destOrgId = Guid.NewGuid();
        var managerUserId = Guid.NewGuid();

        _currentUserServiceMock.Setup(s => s.UserId).Returns(senderUserId);
        _currentUserServiceMock.Setup(s => s.OrganizationId).Returns(senderOrgId);
        _currentUserServiceMock.Setup(s => s.IsInRole("CenterManager")).Returns(true);
        GivenUser(senderUserId, "مدیر مرکز مبدا");
        GivenOrganization(destOrgId, "مرکز مقصد", true, managerUserId);

        _permissionRepoMock.Setup(p => p.GetActivePermissionAsync(senderOrgId, destOrgId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CrossCenterPermission
            {
                Id = Guid.NewGuid(),
                SourceOrganizationId = senderOrgId,
                DestinationOrganizationId = destOrgId,
                IsActive = true
            });

        var service = CreateService();
        var request = new CreateNotificationRequest
        {
            Title = "Cross Center Authorized",
            Message = "Hello Org 2",
            Type = MessageType.Information,
            Priority = MessagePriority.Normal,
            PublishStartAtUtc = DateTime.UtcNow,
            RecipientOrganizationIds = new List<Guid> { destOrgId }
        };

        var result = await service.CreateNotificationAsync(request);

        Assert.NotNull(result);
        Assert.Equal("Cross Center Authorized", result.Title);
        _notificationRepoMock.Verify(n => n.AddAsync(
            It.Is<Domain.Entities.Notification>(notification =>
                notification.Recipients.Count == 1
                && notification.Recipients.First().RecipientUserId == managerUserId
                && notification.Recipients.First().RecipientOrganizationId == destOrgId),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateNotification_WhenRecipientHasRead_ThrowsInvalidOperationException()
    {
        var senderId = Guid.NewGuid();
        var notificationId = Guid.NewGuid();

        _currentUserServiceMock.Setup(s => s.UserId).Returns(senderId);
        _notificationRepoMock.Setup(r => r.GetByIdAsync(notificationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Domain.Entities.Notification
            {
                Id = notificationId,
                SenderUserId = senderId,
                Status = PublicationStatus.Published,
                PublishStartAtUtc = DateTime.UtcNow.AddHours(-1)
            });
        _notificationRepoMock.Setup(r => r.GetRecipientsAsync(notificationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<NotificationRecipient>
            {
                new() { NotificationId = notificationId, RecipientUserId = Guid.NewGuid(), IsRead = true }
            });

        var service = CreateService();
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.UpdateNotificationAsync(notificationId, new UpdateNotificationRequest
            {
                Title = "ویرایش",
                Message = "متن جدید",
                Type = MessageType.Information,
                Priority = MessagePriority.Normal
            }));

        Assert.Contains("مشاهده یا تایید شده است", ex.Message);
        _notificationRepoMock.Verify(r => r.UpdateAsync(It.IsAny<Domain.Entities.Notification>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UpdateNotification_WhenUnread_UpdatesFieldsAndRecipients()
    {
        var senderId = Guid.NewGuid();
        var notificationId = Guid.NewGuid();
        var recipientOrgId = Guid.NewGuid();
        var managerId = Guid.NewGuid();
        var notification = new Domain.Entities.Notification
        {
            Id = notificationId,
            SenderUserId = senderId,
            Status = PublicationStatus.Published,
            PublishStartAtUtc = DateTime.UtcNow.AddHours(-1),
            Title = "قبلی",
            Message = "متن قبلی"
        };

        _currentUserServiceMock.Setup(s => s.UserId).Returns(senderId);
        _notificationRepoMock.Setup(r => r.GetByIdAsync(notificationId, It.IsAny<CancellationToken>())).ReturnsAsync(notification);
        _notificationRepoMock.Setup(r => r.GetRecipientsAsync(notificationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<NotificationRecipient>
            {
                new() { NotificationId = notificationId, RecipientUserId = Guid.NewGuid(), IsRead = false }
            });
        _notificationRepoMock.Setup(r => r.GetByIdWithDetailsAsync(notificationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(notification);

        GivenUser(senderId, "مدیر سامانه");
        GivenOrganization(recipientOrgId, "مرکز جدید", true, managerId);

        var service = CreateService();
        var result = await service.UpdateNotificationAsync(notificationId, new UpdateNotificationRequest
        {
            Title = "عنوان اصلاح شده",
            Message = "متن اصلاح شده",
            Type = MessageType.Warning,
            Priority = MessagePriority.High,
            RequiresAcknowledgment = true,
            RecipientOrganizationIds = new List<Guid> { recipientOrgId }
        });

        Assert.Equal("عنوان اصلاح شده", notification.Title);
        Assert.Equal(MessageType.Warning, notification.Type);
        Assert.True(notification.RequiresAcknowledgment);
        Assert.Equal("مدیر سامانه", result.SenderName);
        _notificationRepoMock.Verify(r => r.UpdateAsync(notification, It.IsAny<CancellationToken>()), Times.Once);
        _notificationRepoMock.Verify(r => r.ReplaceRecipientsAsync(
            notificationId,
            It.Is<IReadOnlyCollection<NotificationRecipient>>(list =>
                list.Count == 1 && list.First().RecipientUserId == managerId),
            senderId,
            It.IsAny<DateTime>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateNotification_WhenRequesterIsNotSenderOrSystemAdmin_ThrowsUnauthorized()
    {
        var notificationId = Guid.NewGuid();
        _currentUserServiceMock.Setup(s => s.UserId).Returns(Guid.NewGuid());
        _notificationRepoMock.Setup(r => r.GetByIdAsync(notificationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Domain.Entities.Notification
            {
                Id = notificationId,
                SenderUserId = Guid.NewGuid(),
                Status = PublicationStatus.Published
            });

        var service = CreateService();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.UpdateNotificationAsync(notificationId, new UpdateNotificationRequest
            {
                Title = "ویرایش",
                Message = "متن",
                Type = MessageType.Information,
                Priority = MessagePriority.Normal
            }));
    }

    [Fact]
    public async Task UpdateNotification_WhenCancelled_ThrowsInvalidOperationException()
    {
        var senderId = Guid.NewGuid();
        var notificationId = Guid.NewGuid();
        _currentUserServiceMock.Setup(s => s.UserId).Returns(senderId);
        _notificationRepoMock.Setup(r => r.GetByIdAsync(notificationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Domain.Entities.Notification
            {
                Id = notificationId,
                SenderUserId = senderId,
                Status = PublicationStatus.Deactivated
            });

        var service = CreateService();
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.UpdateNotificationAsync(notificationId, new UpdateNotificationRequest
            {
                Title = "ویرایش",
                Message = "متن",
                Type = MessageType.Information,
                Priority = MessagePriority.Normal
            }));

        Assert.Contains("لغو شده", ex.Message);
    }

    [Fact]
    public async Task CancelNotification_SetsWithdrawnStatusWithoutDeleting()
    {
        var senderId = Guid.NewGuid();
        var notificationId = Guid.NewGuid();
        var notification = new Domain.Entities.Notification
        {
            Id = notificationId,
            SenderUserId = senderId,
            Status = PublicationStatus.Published,
            PublishStartAtUtc = DateTime.UtcNow.AddHours(-1),
            Recipients = new List<NotificationRecipient>
            {
                new() { NotificationId = notificationId, RecipientUserId = Guid.NewGuid() }
            }
        };

        _currentUserServiceMock.Setup(s => s.UserId).Returns(senderId);
        _notificationRepoMock.Setup(r => r.GetByIdWithDetailsAsync(notificationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(notification);
        GivenUser(senderId, "مدیر سامانه");

        var service = CreateService();
        var result = await service.CancelNotificationAsync(notificationId);

        Assert.Equal(PublicationStatus.Deactivated, notification.Status);
        Assert.Equal(PublicationStatus.Deactivated, result.Status);
        Assert.Single(notification.Recipients);
        _notificationRepoMock.Verify(r => r.UpdateAsync(notification, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CancelNotification_WhenAlreadyCancelled_ThrowsInvalidOperationException()
    {
        var senderId = Guid.NewGuid();
        var notificationId = Guid.NewGuid();
        _currentUserServiceMock.Setup(s => s.UserId).Returns(senderId);
        _notificationRepoMock.Setup(r => r.GetByIdWithDetailsAsync(notificationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Domain.Entities.Notification
            {
                Id = notificationId,
                SenderUserId = senderId,
                Status = PublicationStatus.Deactivated
            });

        var service = CreateService();
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => service.CancelNotificationAsync(notificationId));
        Assert.Contains("قبلاً لغو شده", ex.Message);
    }

    [Fact]
    public async Task CancelNotification_WhenRequesterIsNotSenderOrSystemAdmin_ThrowsUnauthorized()
    {
        var notificationId = Guid.NewGuid();
        _currentUserServiceMock.Setup(s => s.UserId).Returns(Guid.NewGuid());
        _notificationRepoMock.Setup(r => r.GetByIdWithDetailsAsync(notificationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Domain.Entities.Notification
            {
                Id = notificationId,
                SenderUserId = Guid.NewGuid(),
                Status = PublicationStatus.Published
            });

        var service = CreateService();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.CancelNotificationAsync(notificationId));
    }

    [Fact]
    public async Task GetStatistics_DerivesSentUnsentReadAndUnreadFromRecipientRecords()
    {
        var senderId = Guid.NewGuid();
        _currentUserServiceMock.Setup(s => s.UserId).Returns(senderId);
        _currentUserServiceMock.Setup(s => s.IsInRole("SystemAdmin")).Returns(true);

        var now = DateTime.UtcNow;
        var sentAndFullyRead = new Domain.Entities.Notification
        {
            Id = Guid.NewGuid(),
            SenderUserId = senderId,
            Status = PublicationStatus.Published,
            PublishStartAtUtc = now.AddHours(-2),
            Recipients = new List<NotificationRecipient>
            {
                new() { RecipientUserId = Guid.NewGuid(), IsRead = true, IsAcknowledged = true },
                new() { RecipientUserId = Guid.NewGuid(), IsRead = true }
            }
        };
        var sentWithUnread = new Domain.Entities.Notification
        {
            Id = Guid.NewGuid(),
            SenderUserId = senderId,
            Status = PublicationStatus.Published,
            PublishStartAtUtc = now.AddHours(-1),
            Recipients = new List<NotificationRecipient>
            {
                new() { RecipientUserId = Guid.NewGuid(), IsRead = false }
            }
        };
        var scheduled = new Domain.Entities.Notification
        {
            Id = Guid.NewGuid(),
            SenderUserId = senderId,
            Status = PublicationStatus.Published,
            PublishStartAtUtc = now.AddDays(1),
            Recipients = new List<NotificationRecipient> { new() { RecipientUserId = Guid.NewGuid() } }
        };
        var draft = new Domain.Entities.Notification
        {
            Id = Guid.NewGuid(),
            SenderUserId = senderId,
            Status = PublicationStatus.Draft,
            PublishStartAtUtc = now
        };
        var cancelled = new Domain.Entities.Notification
        {
            Id = Guid.NewGuid(),
            SenderUserId = senderId,
            Status = PublicationStatus.Deactivated,
            PublishStartAtUtc = now.AddDays(-1)
        };

        _notificationRepoMock.Setup(r => r.GetSentByUserAsync(senderId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Domain.Entities.Notification>
            {
                sentAndFullyRead, sentWithUnread, scheduled, draft, cancelled
            });

        var service = CreateService();
        var statistics = await service.GetStatisticsAsync();

        Assert.Equal(2, statistics.SentMessages);
        Assert.Equal(2, statistics.UnsentMessages);
        Assert.Equal(1, statistics.ReadMessages);
        Assert.Equal(1, statistics.UnreadMessages);
        Assert.Equal(1, statistics.DraftMessages);
        Assert.Equal(1, statistics.ScheduledMessages);
        Assert.Equal(1, statistics.CancelledMessages);
        Assert.Equal(3, statistics.TotalRecipients);
        Assert.Equal(2, statistics.ReadRecipients);
        Assert.Equal(1, statistics.AcknowledgedRecipients);
    }

    [Fact]
    public async Task GetUnreadCount_ReturnsRecipientScopedCount()
    {
        var userId = Guid.NewGuid();
        _currentUserServiceMock.Setup(s => s.UserId).Returns(userId);
        _notificationRepoMock
            .Setup(r => r.CountUnreadForUserAsync(userId, It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(4);

        var service = CreateService();
        var count = await service.GetUnreadCountAsync();

        Assert.Equal(4, count);
    }

    [Fact]
    public async Task GetSent_ReturnsActualSenderNameFromDirectory()
    {
        var senderId = Guid.NewGuid();
        _currentUserServiceMock.Setup(s => s.UserId).Returns(senderId);
        GivenUser(senderId, "زهرا کریمی");

        _notificationRepoMock.Setup(r => r.GetSentByUserAsync(senderId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Domain.Entities.Notification>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    SenderUserId = senderId,
                    Title = "پیام",
                    Message = "متن",
                    Status = PublicationStatus.Published,
                    PublishStartAtUtc = DateTime.UtcNow.AddHours(-1)
                }
            });

        var service = CreateService();
        var messages = await service.GetSentAsync();

        Assert.Single(messages);
        Assert.Equal("زهرا کریمی", messages[0].SenderName);
        Assert.NotEqual("مدیریت ارشد سیستم", messages[0].SenderName);
    }

    [Fact]
    public async Task GetRecipients_ReturnsRecipientAndOrganizationNames()
    {
        var senderId = Guid.NewGuid();
        var notificationId = Guid.NewGuid();
        var recipientUserId = Guid.NewGuid();
        var organizationId = Guid.NewGuid();

        _currentUserServiceMock.Setup(s => s.UserId).Returns(senderId);
        _currentUserServiceMock.Setup(s => s.IsInRole("SystemAdmin")).Returns(true);
        _notificationRepoMock.Setup(r => r.GetByIdAsync(notificationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Domain.Entities.Notification { Id = notificationId, SenderUserId = senderId });
        _notificationRepoMock.Setup(r => r.GetRecipientsAsync(notificationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<NotificationRecipient>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    NotificationId = notificationId,
                    RecipientUserId = recipientUserId,
                    RecipientOrganizationId = organizationId,
                    IsRead = true
                }
            });

        GivenUser(recipientUserId, "سارا محمدی", organizationId);
        GivenOrganization(organizationId, "کلینیک آریا", true, recipientUserId);

        var service = CreateService();
        var recipients = await service.GetRecipientsForNotificationAsync(notificationId);

        Assert.Single(recipients);
        Assert.Equal("سارا محمدی", recipients[0].RecipientName);
        Assert.Equal("کلینیک آریا", recipients[0].RecipientOrganizationName);
        Assert.True(recipients[0].IsRead);
    }

    [Fact]
    public async Task MarkAsRead_WhenCurrentUserIsNotRecipient_ThrowsKeyNotFound()
    {
        var notificationId = Guid.NewGuid();
        _currentUserServiceMock.Setup(s => s.UserId).Returns(Guid.NewGuid());
        _notificationRepoMock
            .Setup(r => r.GetRecipientAsync(notificationId, It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((NotificationRecipient?)null);

        var service = CreateService();
        var ex = await Assert.ThrowsAsync<KeyNotFoundException>(() => service.MarkAsReadAsync(notificationId));
        Assert.Contains("گیرنده برای این پیام یافت نشد", ex.Message);
    }

    [Fact]
    public async Task GetRepliesForThread_GroupMessage_IsolatesRecipientThreads()
    {
        var senderUserId = Guid.NewGuid();
        var recipientAUserId = Guid.NewGuid();
        var recipientBUserId = Guid.NewGuid();
        var notificationId = Guid.NewGuid();

        var notification = new Domain.Entities.Notification
        {
            Id = notificationId,
            SenderUserId = senderUserId,
            Title = "Group Announcement",
            Message = "Hello everyone",
            Recipients = new List<NotificationRecipient>
            {
                new NotificationRecipient { NotificationId = notificationId, RecipientUserId = recipientAUserId },
                new NotificationRecipient { NotificationId = notificationId, RecipientUserId = recipientBUserId }
            }
        };

        _notificationRepoMock.Setup(r => r.GetByIdWithDetailsAsync(notificationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(notification);

        _currentUserServiceMock.Setup(s => s.UserId).Returns(recipientAUserId);

        _notificationRepoMock.Setup(r => r.GetRepliesForThreadAsync(notificationId, recipientAUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<NotificationReply>
            {
                new NotificationReply { Id = Guid.NewGuid(), NotificationId = notificationId, RecipientUserId = recipientAUserId, SenderUserId = recipientAUserId, Content = "A's private reply" }
            });

        var service = CreateService();
        var replies = await service.GetRepliesForThreadAsync(notificationId, recipientBUserId);

        Assert.Single(replies);
        Assert.Equal("A's private reply", replies[0].Content);
        _notificationRepoMock.Verify(r => r.GetRepliesForThreadAsync(notificationId, recipientAUserId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Acknowledge_WhenNotRequired_ThrowsInvalidOperationException()
    {
        var userId = Guid.NewGuid();
        var notificationId = Guid.NewGuid();

        _currentUserServiceMock.Setup(s => s.UserId).Returns(userId);
        _notificationRepoMock.Setup(r => r.GetByIdAsync(notificationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Domain.Entities.Notification
            {
                Id = notificationId,
                RequiresAcknowledgment = false
            });

        var service = CreateService();
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => service.AcknowledgeAsync(notificationId));
        Assert.Contains("نیازمند تایید رسمی دریافت نیست", ex.Message);
    }

    [Fact]
    public async Task RegisterDevice_SavesOrUpdatesUserDevice()
    {
        var userId = Guid.NewGuid();
        var orgId = Guid.NewGuid();
        var token = "FCM_TOKEN_12345";

        _currentUserServiceMock.Setup(s => s.UserId).Returns(userId);
        _currentUserServiceMock.Setup(s => s.OrganizationId).Returns(orgId);

        _deviceRepoMock.Setup(d => d.GetByDeviceTokenAsync(token, It.IsAny<CancellationToken>()))
            .ReturnsAsync((UserDevice?)null);

        var service = CreateService();
        var request = new RegisterDeviceRequest
        {
            DeviceToken = token,
            DeviceType = "Android"
        };

        await service.RegisterDeviceAsync(request);

        _deviceRepoMock.Verify(d => d.AddAsync(It.Is<UserDevice>(ud => ud.DeviceToken == token && ud.UserId == userId && ud.OrganizationId == orgId), It.IsAny<CancellationToken>()), Times.Once);
    }
}
