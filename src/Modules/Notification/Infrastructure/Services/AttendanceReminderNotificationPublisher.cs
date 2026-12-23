using AriaHR.Modules.Notification.Application.Services;
using AriaHR.Shared.Contracts.Attendance;
using AriaHR.Shared.Contracts.Notification;

namespace AriaHR.Modules.Notification.Infrastructure.Services;

/// <summary>
/// Delivers attendance reminders as persistent internal (in-app) notifications.
/// </summary>
public sealed class AttendanceReminderNotificationPublisher : IAttendanceReminderPublisher
{
    private readonly IInternalNotificationService _internalNotifications;

    public AttendanceReminderNotificationPublisher(IInternalNotificationService internalNotifications)
    {
        _internalNotifications = internalNotifications ?? throw new ArgumentNullException(nameof(internalNotifications));
    }

    public async Task<Guid> PublishAsync(AttendanceReminderMessage message, CancellationToken cancellationToken = default)
    {
        if (message == null)
            throw new ArgumentNullException(nameof(message));

        var isCheckOut = message.ReminderStage.Contains("CheckOut", StringComparison.OrdinalIgnoreCase);
        var title = isCheckOut ? "یادآوری ثبت خروج" : "یادآوری ثبت ورود";
        var body = isCheckOut
            ? "خروج شما برای شیفت کاری امروز هنوز ثبت نشده است. لطفاً خروج خود را ثبت کنید."
            : "ورود شما برای شیفت کاری امروز هنوز ثبت نشده است. لطفاً ورود خود را ثبت کنید.";

        var notificationId = await _internalNotifications.NotifyAsync(new InternalNotificationRequest
        {
            Title = title,
            Message = body,
            Type = "Warning",
            Priority = 2,
            SenderOrganizationId = message.OrganizationId,
            RecipientUserIds = new[] { message.RecipientUserId },
            RelatedEntityId = message.ReminderId,
            RelatedEntityType = "AttendanceReminderDispatch"
        }, cancellationToken);

        return notificationId;
    }
}