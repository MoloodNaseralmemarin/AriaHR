using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.Repositories;
using AriaHR.Shared.Services;

namespace AriaHR.Modules.Attendance.Application.UseCases;

public class GetCenterSmsPolicyUseCase : IGetCenterSmsPolicyUseCase
{
    private readonly ICenterSmsPolicyRepository _repo;
    private readonly ICurrentUserService _currentUser;

    public GetCenterSmsPolicyUseCase(ICenterSmsPolicyRepository repo, ICurrentUserService currentUser)
    {
        _repo = repo ?? throw new ArgumentNullException(nameof(repo));
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
    }

    public async Task<CenterSmsPolicyDto> ExecuteAsync(Guid organizationId, Guid centerId, CancellationToken cancellationToken = default)
    {
        var orgId = _currentUser.ResolveOrganizationId(organizationId == Guid.Empty ? null : organizationId);
        if (!_currentUser.IsInRole("SystemAdmin") && !_currentUser.IsInRole("CenterManager"))
        {
            throw new UnauthorizedAccessException("عدم دسترسی");
        }
        if (!_currentUser.IsInRole("SystemAdmin") && orgId != organizationId && organizationId != Guid.Empty)
        {
            throw new UnauthorizedAccessException("عدم دسترسی");
        }

        var policy = await _repo.GetByCenterAsync(orgId == Guid.Empty ? organizationId : orgId, centerId, cancellationToken);
        if (policy == null)
        {
            policy = new Domain.Entities.CenterSmsPolicy
            {
                OrganizationId = orgId == Guid.Empty ? organizationId : orgId,
                CenterId = centerId
            };
        }
        return Map(policy);
    }

    private static CenterSmsPolicyDto Map(Domain.Entities.CenterSmsPolicy p) => new()
    {
        OrganizationId = p.OrganizationId,
        CenterId = p.CenterId,
        SmsEnabled = p.SmsEnabled,
        LateArrivalSmsEnabled = p.LateArrivalSmsEnabled,
        MissingCheckInSmsEnabled = p.MissingCheckInSmsEnabled,
        MissingCheckOutSmsEnabled = p.MissingCheckOutSmsEnabled,
        AttendanceReminderSmsEnabled = p.AttendanceReminderSmsEnabled,
        CorrectionRequestSmsEnabled = p.CorrectionRequestSmsEnabled,
        GracePeriodMinutes = p.GracePeriodMinutes,
        CheckInFirstMinutes = p.CheckInFirstMinutes,
        CheckInSecondMinutes = p.CheckInSecondMinutes,
        CheckOutFirstMinutes = p.CheckOutFirstMinutes,
        CheckOutSecondMinutes = p.CheckOutSecondMinutes,
        MaxReminderAttempts = p.MaxReminderAttempts,
        NotificationStartHour = p.NotificationStartHour,
        NotificationEndHour = p.NotificationEndHour,
        RecipientPolicy = p.RecipientPolicy,
        ManagerNotificationsEnabled = p.ManagerNotificationsEnabled,
        TimeZoneId = p.TimeZoneId
    };
}