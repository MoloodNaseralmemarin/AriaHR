using AriaHR.Modules.Attendance.Application.Repositories;
using AriaHR.Modules.Attendance.Domain.Entities;
using AriaHR.Modules.Attendance.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AriaHR.Modules.Attendance.Infrastructure.Repositories;

public class AttendanceReminderPolicyRepository : IAttendanceReminderPolicyRepository
{
    private readonly AttendanceDbContext _db;
    public AttendanceReminderPolicyRepository(AttendanceDbContext db) => _db = db;

    public async Task<AttendanceReminderPolicy?> GetByScopeAsync(Guid organizationId, Guid? centerId, CancellationToken ct = default)
    {
        if (centerId.HasValue && centerId.Value != Guid.Empty)
        {
            var centerPolicy = await _db.AttendanceReminderPolicies.FirstOrDefaultAsync(x => x.OrganizationId == organizationId && x.CenterId == centerId.Value, ct);
            if (centerPolicy != null) return centerPolicy;
        }
        return await _db.AttendanceReminderPolicies.FirstOrDefaultAsync(x => x.OrganizationId == organizationId && x.CenterId == null, ct);
    }
}