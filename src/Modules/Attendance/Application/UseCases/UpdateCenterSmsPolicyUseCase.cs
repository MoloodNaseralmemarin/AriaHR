using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.Repositories;
using AriaHR.Shared.Services;

namespace AriaHR.Modules.Attendance.Application.UseCases;

public class UpdateCenterSmsPolicyUseCase : IUpdateCenterSmsPolicyUseCase
{
    private readonly ICenterSmsPolicyRepository _repo;
    private readonly ICurrentUserService _currentUser;

    public UpdateCenterSmsPolicyUseCase(ICenterSmsPolicyRepository repo, ICurrentUserService currentUser)
    {
        _repo = repo ?? throw new ArgumentNullException(nameof(repo));
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
    }

    public async Task<CenterSmsPolicyDto> ExecuteAsync(Guid organizationId, Guid centerId, UpdateCenterSmsPolicyRequest request, CancellationToken cancellationToken = default)
    {
        if (!_currentUser.IsInRole("SystemAdmin"))
        {
            throw new UnauthorizedAccessException("عدم دسترسی");
        }

        var orgId = _currentUser.ResolveOrganizationId(organizationId == Guid.Empty ? null : organizationId);
        if (orgId == Guid.Empty) orgId = organizationId;

        var existing = await _repo.GetByCenterAsync(orgId, centerId, cancellationToken);
        bool isNew = existing == null;
        if (existing == null)
        {
            existing = new Domain.Entities.CenterSmsPolicy { OrganizationId = orgId, CenterId = centerId };
            await _repo.AddAsync(existing, cancellationToken);
        }

        existing!.SmsEnabled = request.SmsEnabled;
        existing!.LateArrivalSmsEnabled = request.LateArrivalSmsEnabled;
        existing!.MissingCheckInSmsEnabled = request.MissingCheckInSmsEnabled;
        existing!.MissingCheckOutSmsEnabled = request.MissingCheckOutSmsEnabled;
        existing!.AttendanceReminderSmsEnabled = request.AttendanceReminderSmsEnabled;
        existing!.CorrectionRequestSmsEnabled = request.CorrectionRequestSmsEnabled;
        existing!.GracePeriodMinutes = request.GracePeriodMinutes;
        existing!.CheckInFirstMinutes = request.CheckInFirstMinutes;
        existing!.CheckInSecondMinutes = request.CheckInSecondMinutes;
        existing!.CheckOutFirstMinutes = request.CheckOutFirstMinutes;
        existing!.CheckOutSecondMinutes = request.CheckOutSecondMinutes;
        existing!.MaxReminderAttempts = request.MaxReminderAttempts;
        existing!.NotificationStartHour = request.NotificationStartHour;
        existing!.NotificationEndHour = request.NotificationEndHour;
        existing!.RecipientPolicy = request.RecipientPolicy ?? "Employee";
        existing!.ManagerNotificationsEnabled = request.ManagerNotificationsEnabled;
        existing!.TimeZoneId = string.IsNullOrWhiteSpace(request.TimeZoneId) ? "Asia/Tehran" : request.TimeZoneId;
        existing!.UpdatedAtUtc = DateTime.UtcNow;

        if (!isNew)
        {
            _repo.Update(existing);
        }
        await _repo.SaveChangesAsync(cancellationToken);

        return new CenterSmsPolicyDto
        {
            OrganizationId = existing!.OrganizationId,
            CenterId = existing!.CenterId,
            SmsEnabled = existing!.SmsEnabled,
            LateArrivalSmsEnabled = existing!.LateArrivalSmsEnabled,
            MissingCheckInSmsEnabled = existing!.MissingCheckInSmsEnabled,
            MissingCheckOutSmsEnabled = existing!.MissingCheckOutSmsEnabled,
            AttendanceReminderSmsEnabled = existing!.AttendanceReminderSmsEnabled,
            CorrectionRequestSmsEnabled = existing!.CorrectionRequestSmsEnabled,
            GracePeriodMinutes = existing!.GracePeriodMinutes,
            CheckInFirstMinutes = existing!.CheckInFirstMinutes,
            CheckInSecondMinutes = existing!.CheckInSecondMinutes,
            CheckOutFirstMinutes = existing!.CheckOutFirstMinutes,
            CheckOutSecondMinutes = existing!.CheckOutSecondMinutes,
            MaxReminderAttempts = existing!.MaxReminderAttempts,
            NotificationStartHour = existing!.NotificationStartHour,
            NotificationEndHour = existing!.NotificationEndHour,
            RecipientPolicy = existing!.RecipientPolicy,
            ManagerNotificationsEnabled = existing!.ManagerNotificationsEnabled,
            TimeZoneId = existing!.TimeZoneId
        };
    }
}