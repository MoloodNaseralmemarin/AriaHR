using AriaHR.Modules.Attendance.Application.Repositories;
using AriaHR.Modules.Attendance.Domain.Enums;
using AriaHR.Modules.Attendance.Domain.Entities;
using AriaHR.Shared.Contracts.Attendance;
using AriaHR.Shared.Contracts.Notification;

namespace AriaHR.Modules.Attendance.Application.Services;

public sealed class AttendanceEventNotificationService : IAttendanceEventNotificationService
{
    private readonly IInternalNotificationService _internalNotifications;
    private readonly ICenterSmsPolicyRepository? _centerPolicyRepository;

    public AttendanceEventNotificationService(
        IInternalNotificationService internalNotifications,
        ICenterSmsPolicyRepository? centerPolicyRepository = null)
    {
        _internalNotifications = internalNotifications ?? throw new ArgumentNullException(nameof(internalNotifications));
        _centerPolicyRepository = centerPolicyRepository;
    }

    public Task NotifyLateArrivalAsync(AttendanceEventNotification request, CancellationToken cancellationToken = default)
        => SendAsync(request, "تأخیر در ورود", SmsTemplates.LateArrival.Replace("{DelayMinutes}", (request.DelayMinutes ?? 0).ToString()), AttendanceNotificationEventType.LateArrival, request.EmployeeUserId, false, cancellationToken);

    public Task NotifyMissingCheckInAsync(AttendanceEventNotification request, CancellationToken cancellationToken = default)
        => SendAsync(request, "عدم ثبت ورود", SmsTemplates.MissingCheckIn, AttendanceNotificationEventType.MissingCheckIn, request.EmployeeUserId, false, cancellationToken);

    public Task NotifyMissingCheckOutAsync(AttendanceEventNotification request, CancellationToken cancellationToken = default)
        => SendAsync(request, "عدم ثبت خروج", SmsTemplates.MissingCheckOut, AttendanceNotificationEventType.MissingCheckOut, request.EmployeeUserId, false, cancellationToken);

    public Task NotifyCorrectionRequestSubmittedAsync(AttendanceCorrectionNotification request, CancellationToken cancellationToken = default)
        => SendCorrectionAsync(request, "درخواست اصلاح تردد ثبت شد", "درخواست اصلاح تردد شما ثبت شد و در انتظار بررسی است.", AttendanceNotificationEventType.CorrectionRequest, request.ManagerUserId, true, cancellationToken);

    public Task NotifyCorrectionRequestApprovedAsync(AttendanceCorrectionNotification request, CancellationToken cancellationToken = default)
        => SendCorrectionAsync(request, "درخواست اصلاح تردد تایید شد", SmsTemplates.CorrectionRequestApproved, AttendanceNotificationEventType.CorrectionRequestApproved, request.EmployeeUserId, false, cancellationToken);

    public Task NotifyCorrectionRequestRejectedAsync(AttendanceCorrectionNotification request, CancellationToken cancellationToken = default)
        => SendCorrectionAsync(request, "درخواست اصلاح تردد رد شد", SmsTemplates.CorrectionRequestRejected, AttendanceNotificationEventType.CorrectionRequestRejected, request.EmployeeUserId, false, cancellationToken);

    public Task NotifyCorrectionRequestReturnedAsync(AttendanceCorrectionNotification request, CancellationToken cancellationToken = default)
        => SendCorrectionAsync(request, "درخواست اصلاح تردد ارجاع شد", SmsTemplates.CorrectionRequestReturned, AttendanceNotificationEventType.CorrectionRequestReturned, request.EmployeeUserId, false, cancellationToken);

    private async Task SendAsync(
        AttendanceEventNotification request,
        string title,
        string message,
        AttendanceNotificationEventType eventType,
        Guid recipientUserId,
        bool toManager,
        CancellationToken cancellationToken)
    {
        if (recipientUserId == Guid.Empty)
        {
            return;
        }

        if (!await IsEventEnabledAsync(request.OrganizationId, request.OrganizationId, eventType, cancellationToken))
        {
            return;
        }

        await _internalNotifications.NotifyAsync(new InternalNotificationRequest
        {
            Title = title,
            Message = message,
            Type = "Warning",
            Priority = 2,
            SenderOrganizationId = request.OrganizationId,
            RecipientUserIds = new[] { recipientUserId },
            RelatedEntityId = request.RelatedEntityId,
            RelatedEntityType = eventType.ToString()
        }, cancellationToken);
    }

    private async Task SendCorrectionAsync(
        AttendanceCorrectionNotification request,
        string title,
        string message,
        AttendanceNotificationEventType eventType,
        Guid? recipientUserId,
        bool toManager,
        CancellationToken cancellationToken)
    {
        if (!recipientUserId.HasValue || recipientUserId.Value == Guid.Empty)
        {
            return;
        }

        if (!await IsEventEnabledAsync(request.OrganizationId, request.OrganizationId, AttendanceNotificationEventType.CorrectionRequest, cancellationToken))
        {
            return;
        }

        await _internalNotifications.NotifyAsync(new InternalNotificationRequest
        {
            Title = title,
            Message = message,
            Type = "Information",
            Priority = 1,
            SenderOrganizationId = request.OrganizationId,
            RecipientUserIds = new[] { recipientUserId.Value },
            RelatedEntityId = request.RequestId,
            RelatedEntityType = eventType.ToString()
        }, cancellationToken);
    }

    private async Task<bool> IsEventEnabledAsync(Guid organizationId, Guid centerId, AttendanceNotificationEventType eventType, CancellationToken cancellationToken)
    {
        if (_centerPolicyRepository == null)
        {
            return true;
        }

        var policy = await _centerPolicyRepository.GetByCenterAsync(organizationId, centerId, cancellationToken);
        if (policy == null)
        {
            return true;
        }

        if (!policy.SmsEnabled)
        {
            return false;
        }

        return eventType switch
        {
            AttendanceNotificationEventType.LateArrival => policy.LateArrivalSmsEnabled,
            AttendanceNotificationEventType.MissingCheckIn => policy.MissingCheckInSmsEnabled,
            AttendanceNotificationEventType.MissingCheckOut => policy.MissingCheckOutSmsEnabled,
            AttendanceNotificationEventType.AttendanceReminder => policy.AttendanceReminderSmsEnabled,
            _ => policy.CorrectionRequestSmsEnabled
        };
    }
}