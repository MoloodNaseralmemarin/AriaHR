using AriaHR.Modules.Reporting.Application.Common;
using AriaHR.Modules.Reporting.Application.DTOs;

namespace AriaHR.Modules.Reporting.Application.UseCases.GetEmployeeDirectory;

public interface IGetEmployeeDirectoryUseCase
{
    Task<ReportResponse<ReportPage<EmployeeDirectoryReportItemDto>>> ExecuteAsync(
        Guid? organizationId,
        int? page,
        int? pageSize,
        CancellationToken cancellationToken = default);
}
