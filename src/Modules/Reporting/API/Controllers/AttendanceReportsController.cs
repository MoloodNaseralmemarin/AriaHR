using AriaHR.Modules.Reporting.Application.Common;
using AriaHR.Modules.Reporting.Application.DTOs;
using AriaHR.Modules.Reporting.Application.Security;
using AriaHR.Modules.Reporting.Application.UseCases.GetIncompleteAttendance;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace AriaHR.Modules.Reporting.API.Controllers;

[ApiController]
[Route("api/reports/attendance")]
[Authorize(Roles = "SystemAdmin,CenterManager")]
public sealed class AttendanceReportsController : ControllerBase
{
    private readonly IGetIncompleteAttendanceUseCase _getIncompleteAttendanceUseCase;

    public AttendanceReportsController(
        IGetIncompleteAttendanceUseCase getIncompleteAttendanceUseCase)
    {
        _getIncompleteAttendanceUseCase = getIncompleteAttendanceUseCase
            ?? throw new ArgumentNullException(nameof(getIncompleteAttendanceUseCase));
    }

    [HttpGet("incomplete")]
    [ProducesResponseType(typeof(ReportResponse<ReportPage<IncompleteAttendanceReportItemDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetIncompleteAttendance(
        [FromQuery] Guid? organizationId,
        [FromQuery] DateOnly? startDate,
        [FromQuery] DateOnly? endDate,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        [FromQuery] Guid? employeeId,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _getIncompleteAttendanceUseCase.ExecuteAsync(
                organizationId,
                startDate,
                endDate,
                page,
                pageSize,
                employeeId,
                cancellationToken);

            return Ok(result);
        }
        catch (ReportingAccessDeniedException)
        {
            return Forbid();
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "ورودی نامعتبر",
                Detail = ex.Message
            });
        }
    }
}