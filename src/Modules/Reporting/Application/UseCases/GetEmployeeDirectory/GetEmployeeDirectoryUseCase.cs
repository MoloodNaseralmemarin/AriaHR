using AriaHR.Modules.Reporting.Application.Common;
using AriaHR.Modules.Reporting.Application.DTOs;
using AriaHR.Modules.Reporting.Application.Security;
using AriaHR.Shared.Contracts.Reporting;
using AriaHR.Shared.Utils;

namespace AriaHR.Modules.Reporting.Application.UseCases.GetEmployeeDirectory;

public sealed class GetEmployeeDirectoryUseCase : IGetEmployeeDirectoryUseCase
{
    private readonly ReportingOrganizationScopeResolver _scopeResolver;
    private readonly IEmployeeReportingReadService _employeeReportingReadService;
    private readonly IIdentityUserReportingReadService _identityUserReportingReadService;

    public GetEmployeeDirectoryUseCase(
        ReportingOrganizationScopeResolver scopeResolver,
        IEmployeeReportingReadService employeeReportingReadService,
        IIdentityUserReportingReadService identityUserReportingReadService)
    {
        _scopeResolver = scopeResolver
            ?? throw new ArgumentNullException(nameof(scopeResolver));
        _employeeReportingReadService = employeeReportingReadService
            ?? throw new ArgumentNullException(nameof(employeeReportingReadService));
        _identityUserReportingReadService = identityUserReportingReadService
            ?? throw new ArgumentNullException(nameof(identityUserReportingReadService));
    }

    public async Task<ReportResponse<ReportPage<EmployeeDirectoryReportItemDto>>> ExecuteAsync(
        Guid? organizationId,
        int? page,
        int? pageSize,
        CancellationToken cancellationToken = default)
    {
        var scopedOrganizationId = _scopeResolver.ResolveOrganizationFilter(organizationId);
        var (resolvedPage, resolvedPageSize) = ReportPagination.Normalize(page, pageSize);

        var directory = await _employeeReportingReadService.GetEmployeeDirectoryAsync(
            scopedOrganizationId,
            resolvedPage,
            resolvedPageSize,
            cancellationToken);

        IReadOnlyDictionary<Guid, IdentityUserDisplayNameData> names =
            directory.Items.Count == 0
                ? new Dictionary<Guid, IdentityUserDisplayNameData>()
                : await _identityUserReportingReadService.GetUserDisplayNamesByIdsAsync(
                    directory.Items.Select(item => item.UserId).Distinct().ToList(),
                    cancellationToken);

        var items = directory.Items
            .Select(item =>
            {
                names.TryGetValue(item.UserId, out var name);

                return new EmployeeDirectoryReportItemDto(
                    item.EmployeeId,
                    name?.FirstName ?? string.Empty,
                    name?.LastName ?? string.Empty,
                    item.PersonnelCode,
                    item.OrganizationId,
                    item.IsActive,
                    item.HasProfileImage
                        ? $"/api/organizations/employees/{item.EmployeeId}/profile-image"
                        : null);
            })
            .ToList();

        var data = new ReportPage<EmployeeDirectoryReportItemDto>(
            items,
            resolvedPage,
            resolvedPageSize,
            directory.TotalCount);

        return new ReportResponse<ReportPage<EmployeeDirectoryReportItemDto>>(
            data,
            DateTime.UtcNow,
            TimezoneHelper.IranTimeZoneId);
    }
}
