using AriaHR.Modules.Reporting.Application.Common;
using AriaHR.Modules.Reporting.Application.DTOs;

namespace AriaHR.Modules.Reporting.Application.UseCases.GetIncompleteAttendance;

public interface IGetIncompleteAttendanceUseCase
{
    Task<ReportResponse<ReportPage<IncompleteAttendanceReportItemDto>>> ExecuteAsync(
        Guid? organizationId,
        DateOnly? startDate,
        DateOnly? endDate,
        CancellationToken cancellationToken = default);

    Task<ReportResponse<ReportPage<IncompleteAttendanceReportItemDto>>> ExecuteAsync(
        Guid? organizationId,
        DateOnly? startDate,
        DateOnly? endDate,
        int? page,
        int? pageSize,
        CancellationToken cancellationToken = default);

    Task<ReportResponse<ReportPage<IncompleteAttendanceReportItemDto>>> ExecuteAsync(
        Guid? organizationId,
        DateOnly? startDate,
        DateOnly? endDate,
        int? page,
        int? pageSize,
        Guid? employeeId,
        CancellationToken cancellationToken = default);
}