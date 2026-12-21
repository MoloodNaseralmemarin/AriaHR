using AriaHR.Modules.Notification.Application.Repositories;
using AriaHR.Modules.Notification.Application.Services;
using AriaHR.Modules.Notification.Domain.Entities;
using AriaHR.Shared.Contracts.Notification;
using Moq;
using Xunit;

namespace AriaHR.Modules.Notification.Tests;

public class InternalNotificationServiceTests
{
    [Fact]
    public async Task NotifyAsync_CreatesPersistentNotification_WithCorrectRecipient()
    {
        var repoMock = new Mock<INotificationRepository>();
        Domain.Entities.Notification? persisted = null;
        repoMock
            .Setup(r => r.AddAsync(It.IsAny<Domain.Entities.Notification>(), It.IsAny<CancellationToken>()))
            .Callback<Domain.Entities.Notification, CancellationToken>((n, _) => persisted = n)
            .Returns(Task.CompletedTask);

        var service = new InternalNotificationService(repoMock.Object);
        var employeeUserId = Guid.NewGuid();
        var orgId = Guid.NewGuid();

        var id = await service.NotifyAsync(new InternalNotificationRequest
        {
            Title = "یادآوری ثبت ورود",
            Message = "ورود شما ثبت نشده است.",
            SenderOrganizationId = orgId,
            RecipientUserIds = new[] { employeeUserId }
        });

        Assert.NotEqual(Guid.Empty, id);
        Assert.NotNull(persisted);
        Assert.Equal("یادآوری ثبت ورود", persisted!.Title);
        Assert.Single(persisted.Recipients);
        Assert.Equal(employeeUserId, persisted.Recipients.First().RecipientUserId);
        Assert.Equal(orgId, persisted.SenderOrganizationId);
    }

    [Fact]
    public async Task NotifyAsync_WithoutRecipients_Throws()
    {
        var repoMock = new Mock<INotificationRepository>();
        var service = new InternalNotificationService(repoMock.Object);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.NotifyAsync(new InternalNotificationRequest
            {
                Title = "t",
                Message = "m",
                RecipientUserIds = Array.Empty<Guid>()
            }));
    }
}