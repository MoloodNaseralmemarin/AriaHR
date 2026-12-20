using AriaHR.Modules.Reporting.Application.Common;
using AriaHR.Modules.Reporting.Application.DTOs;
using AriaHR.Modules.Reporting.Application.Security;
using AriaHR.Shared.Contracts.Reporting;
using AriaHR.Shared.Utils;

namespace AriaHR.Modules.Reporting.Application.UseCases.GetEmployeeHeadcount;

public sealed class GetEmployeeHeadcountUseCase : IGetEmployeeHeadcountUseCase
{
    private readonly ReportingOrganizationScopeResolver _scopeResolver;
    private readonly IEmployeeReportingReadService _employeeReportingReadService;

    public GetEmployeeHeadcountUseCase(
        ReportingOrganizationScopeResolver scopeResolver,
        IEmployeeReportingReadService employeeReportingReadService)
    {
        _scopeResolver = scopeResolver
            ?? throw new ArgumentNullException(nameof(scopeResolver));
        _employeeReportingReadService = employeeReportingReadService
            ?? throw new ArgumentNullException(nameof(employeeReportingReadService));
    }

    public async Task<ReportResponse<EmployeeHeadcountReportDto>> ExecuteAsync(
        Guid? organizationId,
        CancellationToken cancellationToken = default)
    {
        var scopedOrganizationId = _scopeResolver.ResolveOrganizationFilter(organizationId);

        var headcount = await _employeeReportingReadService.GetEmployeeHeadcountAsync(
            scopedOrganizationId,
            cancellationToken);

        var data = new EmployeeHeadcountReportDto(
            headcount.OrganizationId,
            headcount.ActiveCount,
            headcount.InactiveCount,
            headcount.TotalCount);

        return new ReportResponse<EmployeeHeadcountReportDto>(
            data,
            DateTime.UtcNow,
            TimezoneHelper.IranTimeZoneId);
    }
}
