using AriaHR.Modules.Organization.Infrastructure.Persistence;
using AriaHR.Shared.Contracts.Attendance;
using Microsoft.EntityFrameworkCore;

namespace AriaHR.Modules.Organization.Infrastructure.Services;

public sealed class AttendanceEmployeeDirectory : IAttendanceEmployeeDirectory
{
    private readonly OrganizationDbContext _organizationDbContext;

    public AttendanceEmployeeDirectory(OrganizationDbContext organizationDbContext)
    {
        _organizationDbContext = organizationDbContext ?? throw new ArgumentNullException(nameof(organizationDbContext));
    }

    public async Task<Guid?> GetUserIdForEmployeeAsync(Guid employeeId, CancellationToken cancellationToken = default)
    {
        if (employeeId == Guid.Empty)
        {
            return null;
        }

        var userId = await _organizationDbContext.Employees
            .AsNoTracking()
            .Where(e => e.Id == employeeId && !e.IsDeleted)
            .Select(e => e.UserId)
            .FirstOrDefaultAsync(cancellationToken);

        return userId == Guid.Empty ? null : userId;
    }

    public async Task<IReadOnlyDictionary<Guid, Guid>> GetUserIdsForEmployeesAsync(
        IEnumerable<Guid> employeeIds,
        CancellationToken cancellationToken = default)
    {
        var ids = (employeeIds ?? Array.Empty<Guid>()).Where(id => id != Guid.Empty).Distinct().ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, Guid>();
        }

        var rows = await _organizationDbContext.Employees
            .AsNoTracking()
            .Where(e => ids.Contains(e.Id) && !e.IsDeleted)
            .Select(e => new { e.Id, e.UserId })
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(r => r.Id, r => r.UserId);
    }

    public Task<Guid?> GetUserIdForManagerAsync(Guid managerUserId, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(managerUserId == Guid.Empty ? null : (Guid?)managerUserId);
    }
}