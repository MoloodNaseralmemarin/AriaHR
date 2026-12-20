using AriaHR.Modules.Attendance.Infrastructure.Persistence;
using AriaHR.Shared.Contracts.Reporting;
using AriaHR.Shared.Utils;
using Microsoft.EntityFrameworkCore;

namespace AriaHR.Modules.Attendance.Infrastructure.Services;

public sealed class AttendanceReportingReadService : IAttendanceReportingReadService
{
    private readonly AttendanceDbContext _dbContext;

    public AttendanceReportingReadService(AttendanceDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public Task<IncompleteAttendancePageData> GetIncompleteAttendanceAsync(
        Guid? organizationId,
        DateOnly? startDate,
        DateOnly? endDate,
        CancellationToken cancellationToken = default)
    {
        return GetIncompleteAttendanceAsync(organizationId, startDate, endDate, 1, 20, null, cancellationToken);
    }

    public Task<IncompleteAttendancePageData> GetIncompleteAttendanceAsync(
        Guid? organizationId,
        DateOnly? startDate,
        DateOnly? endDate,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        return GetIncompleteAttendanceAsync(organizationId, startDate, endDate, page, pageSize, null, cancellationToken);
    }

    public async Task<IncompleteAttendancePageData> GetIncompleteAttendanceAsync(
        Guid? organizationId,
        DateOnly? startDate,
        DateOnly? endDate,
        int page,
        int pageSize,
        Guid? employeeId,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.AttendanceRecords
            .AsNoTracking()
            .Where(r => !r.IsDeleted && r.CheckOutTime == null);

        if (organizationId.HasValue && organizationId.Value != Guid.Empty)
        {
            var scopedOrganizationId = organizationId.Value;
            query = query.Where(r => r.OrganizationId == scopedOrganizationId);
        }

        if (employeeId.HasValue && employeeId.Value != Guid.Empty)
        {
            var scopedEmployeeId = employeeId.Value;
            query = query.Where(r => r.EmployeeId == scopedEmployeeId);
        }

        if (startDate.HasValue)
        {
            var startUtc = TimezoneHelper.ConvertIranLocalDateToUtcStart(startDate.Value);
            query = query.Where(r => r.CheckInTime >= startUtc);
        }

        if (endDate.HasValue)
        {
            var endExclusiveUtc = TimezoneHelper.ConvertIranLocalDateToUtcEndExclusive(endDate.Value);
            query = query.Where(r => r.CheckInTime < endExclusiveUtc);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var resolvedPage = page < 1 ? 1 : page;
        var resolvedPageSize = pageSize < 1 ? 20 : pageSize;

        var skip = (long)(resolvedPage - 1) * resolvedPageSize;
        if (skip >= totalCount)
        {
            return new IncompleteAttendancePageData(
                Array.Empty<IncompleteAttendanceItemData>(),
                totalCount);
        }

        var rows = await query
            .OrderByDescending(r => r.CheckInTime)
            .ThenBy(r => r.Id)
            .Skip((int)skip)
            .Take(resolvedPageSize)
            .Select(r => new
            {
                AttendanceId = r.Id,
                r.EmployeeId,
                r.OrganizationId,
                r.CheckInTime,
                r.WorkLocationId,
                r.Status,
                r.Method
            })
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(row => new IncompleteAttendanceItemData(
                row.AttendanceId,
                row.EmployeeId,
                row.OrganizationId,
                row.CheckInTime,
                row.WorkLocationId,
                row.Status,
                row.Method))
            .ToList();

        return new IncompleteAttendancePageData(items, totalCount);
    }
}