using AriaHR.Modules.Reporting.Application.Common;
using AriaHR.Modules.Reporting.Application.DTOs;
using AriaHR.Modules.Reporting.Application.Security;
using AriaHR.Shared.Contracts.Reporting;
using AriaHR.Shared.Utils;

namespace AriaHR.Modules.Reporting.Application.UseCases.GetIncompleteAttendance;

public sealed class GetIncompleteAttendanceUseCase : IGetIncompleteAttendanceUseCase
{
    private readonly ReportingOrganizationScopeResolver _scopeResolver;
    private readonly IAttendanceReportingReadService _attendanceReportingReadService;
    private readonly IEmployeeReportingReadService? _employeeReportingReadService;
    private readonly IIdentityUserReportingReadService? _identityUserReportingReadService;

    public GetIncompleteAttendanceUseCase(
        ReportingOrganizationScopeResolver scopeResolver,
        IAttendanceReportingReadService attendanceReportingReadService,
        IEmployeeReportingReadService? employeeReportingReadService = null,
        IIdentityUserReportingReadService? identityUserReportingReadService = null)
    {
        _scopeResolver = scopeResolver
            ?? throw new ArgumentNullException(nameof(scopeResolver));
        _attendanceReportingReadService = attendanceReportingReadService
            ?? throw new ArgumentNullException(nameof(attendanceReportingReadService));
        _employeeReportingReadService = employeeReportingReadService;
        _identityUserReportingReadService = identityUserReportingReadService;
    }

    public Task<ReportResponse<ReportPage<IncompleteAttendanceReportItemDto>>> ExecuteAsync(
        Guid? organizationId,
        DateOnly? startDate,
        DateOnly? endDate,
        CancellationToken cancellationToken = default)
    {
        return ExecuteAsync(organizationId, startDate, endDate, null, null, null, cancellationToken);
    }

    public Task<ReportResponse<ReportPage<IncompleteAttendanceReportItemDto>>> ExecuteAsync(
        Guid? organizationId,
        DateOnly? startDate,
        DateOnly? endDate,
        int? page,
        int? pageSize,
        CancellationToken cancellationToken = default)
    {
        return ExecuteAsync(organizationId, startDate, endDate, page, pageSize, null, cancellationToken);
    }

    public async Task<ReportResponse<ReportPage<IncompleteAttendanceReportItemDto>>> ExecuteAsync(
        Guid? organizationId,
        DateOnly? startDate,
        DateOnly? endDate,
        int? page,
        int? pageSize,
        Guid? employeeId,
        CancellationToken cancellationToken = default)
    {
        if (startDate.HasValue && endDate.HasValue && startDate.Value > endDate.Value)
        {
            throw new ArgumentException("تاریخ شروع نمی‌تواند بعد از تاریخ پایان باشد.", nameof(startDate));
        }

        var scopedOrganizationId = _scopeResolver.ResolveOrganizationFilter(organizationId);
        var (resolvedPage, resolvedPageSize) = ReportPagination.Normalize(page, pageSize);

        var attendancePage = await _attendanceReportingReadService.GetIncompleteAttendanceAsync(
            scopedOrganizationId,
            startDate,
            endDate,
            resolvedPage,
            resolvedPageSize,
            employeeId,
            cancellationToken);

        IReadOnlyDictionary<Guid, EmployeeDirectoryItemData> employees =
            new Dictionary<Guid, EmployeeDirectoryItemData>();

        if (_employeeReportingReadService is not null && attendancePage.Items.Count > 0)
        {
            employees = await _employeeReportingReadService.GetEmployeesByIdsAsync(
                attendancePage.Items.Select(item => item.EmployeeId).Distinct().ToList(),
                cancellationToken);
        }

        IReadOnlyDictionary<Guid, IdentityUserDisplayNameData> names =
            new Dictionary<Guid, IdentityUserDisplayNameData>();

        if (_identityUserReportingReadService is not null && employees.Count > 0)
        {
            names = await _identityUserReportingReadService.GetUserDisplayNamesByIdsAsync(
                employees.Values.Select(item => item.UserId).Distinct().ToList(),
                cancellationToken);
        }

        var items = attendancePage.Items
            .Select(item =>
            {
                employees.TryGetValue(item.EmployeeId, out var employee);
                IdentityUserDisplayNameData? name = null;

                if (employee is not null)
                {
                    names.TryGetValue(employee.UserId, out name);
                }

                return new IncompleteAttendanceReportItemDto(
                    item.AttendanceId,
                    item.EmployeeId,
                    name?.FirstName ?? string.Empty,
                    name?.LastName ?? string.Empty,
                    employee?.PersonnelCode ?? string.Empty,
                    item.OrganizationId,
                    item.CheckInTime,
                    item.WorkLocationId,
                    item.Status,
                    item.Method,
                    employee?.HasProfileImage == true
                        ? $"/api/organizations/employees/{item.EmployeeId}/profile-image"
                        : null);
            })
            .ToList();

        var data = new ReportPage<IncompleteAttendanceReportItemDto>(
            items,
            resolvedPage,
            resolvedPageSize,
            attendancePage.TotalCount);

        return new ReportResponse<ReportPage<IncompleteAttendanceReportItemDto>>(
            data,
            DateTime.UtcNow,
            TimezoneHelper.IranTimeZoneId);
    }
}