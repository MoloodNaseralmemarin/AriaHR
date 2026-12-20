using AriaHR.Modules.Reporting.Application.Common;
using AriaHR.Modules.Reporting.Application.DTOs;

namespace AriaHR.Modules.Reporting.Application.UseCases.GetEmployeeHeadcount;

public interface IGetEmployeeHeadcountUseCase
{
    Task<ReportResponse<EmployeeHeadcountReportDto>> ExecuteAsync(
        Guid? organizationId,
        CancellationToken cancellationToken = default);
}
