using AriaHR.Modules.Reporting.Application.Common;
using AriaHR.Modules.Reporting.Application.DTOs;
using AriaHR.Modules.Reporting.Application.Security;
using AriaHR.Modules.Reporting.Application.UseCases.GetEmployeeDirectory;
using AriaHR.Modules.Reporting.Application.UseCases.GetEmployeeHeadcount;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace AriaHR.Modules.Reporting.API.Controllers;

[ApiController]
[Route("api/reports/employees")]
[Authorize(Roles = "SystemAdmin,CenterManager")]
public sealed class EmployeeReportsController : ControllerBase
{
    private readonly IGetEmployeeHeadcountUseCase _getEmployeeHeadcountUseCase;
    private readonly IGetEmployeeDirectoryUseCase _getEmployeeDirectoryUseCase;

    public EmployeeReportsController(
        IGetEmployeeHeadcountUseCase getEmployeeHeadcountUseCase,
        IGetEmployeeDirectoryUseCase getEmployeeDirectoryUseCase)
    {
        _getEmployeeHeadcountUseCase = getEmployeeHeadcountUseCase
            ?? throw new ArgumentNullException(nameof(getEmployeeHeadcountUseCase));
        _getEmployeeDirectoryUseCase = getEmployeeDirectoryUseCase
            ?? throw new ArgumentNullException(nameof(getEmployeeDirectoryUseCase));
    }

    [HttpGet("headcount")]
    [ProducesResponseType(typeof(ReportResponse<EmployeeHeadcountReportDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetHeadcount(
        [FromQuery] Guid? organizationId,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _getEmployeeHeadcountUseCase.ExecuteAsync(
                organizationId,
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

    [HttpGet("directory")]
    [ProducesResponseType(typeof(ReportResponse<ReportPage<EmployeeDirectoryReportItemDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetDirectory(
        [FromQuery] Guid? organizationId,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _getEmployeeDirectoryUseCase.ExecuteAsync(
                organizationId,
                page,
                pageSize,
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
