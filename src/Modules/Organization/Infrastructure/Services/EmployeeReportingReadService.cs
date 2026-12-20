using AriaHR.Modules.Organization.Infrastructure.Persistence;
using AriaHR.Shared.Contracts.Reporting;
using Microsoft.EntityFrameworkCore;

namespace AriaHR.Modules.Organization.Infrastructure.Services;

public sealed class EmployeeReportingReadService : IEmployeeReportingReadService
{
    private readonly OrganizationDbContext _dbContext;

    public EmployeeReportingReadService(OrganizationDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task<EmployeeHeadcountData> GetEmployeeHeadcountAsync(
        Guid? organizationId,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Employees
            .AsNoTracking()
            .Where(e => !e.IsDeleted);

        if (organizationId.HasValue)
        {
            var scopedOrganizationId = organizationId.Value;
            query = query.Where(e => e.OrganizationId == scopedOrganizationId);
        }

        var grouped = await query
            .GroupBy(e => e.IsActive)
            .Select(group => new
            {
                IsActive = group.Key,
                Count = group.Count()
            })
            .ToListAsync(cancellationToken);

        var activeCount = grouped.Where(item => item.IsActive).Sum(item => item.Count);
        var inactiveCount = grouped.Where(item => !item.IsActive).Sum(item => item.Count);

        return new EmployeeHeadcountData(
            organizationId,
            activeCount,
            inactiveCount,
            activeCount + inactiveCount);
    }

    public async Task<EmployeeDirectoryPageData> GetEmployeeDirectoryAsync(
        Guid? organizationId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Employees
            .AsNoTracking()
            .Where(e => !e.IsDeleted);

        if (organizationId.HasValue)
        {
            var scopedOrganizationId = organizationId.Value;
            query = query.Where(e => e.OrganizationId == scopedOrganizationId);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var skip = (long)(page - 1) * pageSize;
        if (skip >= totalCount)
        {
            return new EmployeeDirectoryPageData(
                Array.Empty<EmployeeDirectoryItemData>(),
                totalCount);
        }

        var rows = await query
            .OrderBy(e => e.PersonnelCode)
            .ThenBy(e => e.Id)
            .Skip((int)skip)
            .Take(pageSize)
            .Select(e => new
            {
                EmployeeId = e.Id,
                e.UserId,
                e.OrganizationId,
                e.PersonnelCode,
                e.IsActive,
                HasProfileImage = e.ProfileImage != null
            })
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(row => new EmployeeDirectoryItemData(
                row.EmployeeId,
                row.UserId,
                row.OrganizationId,
                row.PersonnelCode,
                row.IsActive,
                row.HasProfileImage))
            .ToList();

        return new EmployeeDirectoryPageData(items, totalCount);
    }

    public async Task<IReadOnlyDictionary<Guid, EmployeeDirectoryItemData>> GetEmployeesByIdsAsync(
        IReadOnlyCollection<Guid> employeeIds,
        CancellationToken cancellationToken = default)
    {
        var result = new Dictionary<Guid, EmployeeDirectoryItemData>();

        if (employeeIds == null || employeeIds.Count == 0)
        {
            return result;
        }

        var distinctIds = employeeIds
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();

        if (distinctIds.Count == 0)
        {
            return result;
        }

        var rows = await _dbContext.Employees
            .AsNoTracking()
            .Where(e => distinctIds.Contains(e.Id) && !e.IsDeleted)
            .Select(e => new
            {
                EmployeeId = e.Id,
                e.UserId,
                e.OrganizationId,
                e.PersonnelCode,
                e.IsActive,
                HasProfileImage = e.ProfileImage != null
            })
            .ToListAsync(cancellationToken);

        foreach (var row in rows)
        {
            result[row.EmployeeId] = new EmployeeDirectoryItemData(
                row.EmployeeId,
                row.UserId,
                row.OrganizationId,
                row.PersonnelCode,
                row.IsActive,
                row.HasProfileImage);
        }

        return result;
    }
}
