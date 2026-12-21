using AriaHR.Modules.Attendance.Domain.Entities;

namespace AriaHR.Modules.Attendance.Application.Repositories;

public interface IAttendanceReminderPolicyRepository
{
    Task<AttendanceReminderPolicy?> GetByScopeAsync(Guid organizationId, Guid? centerId, CancellationToken cancellationToken = default);
}