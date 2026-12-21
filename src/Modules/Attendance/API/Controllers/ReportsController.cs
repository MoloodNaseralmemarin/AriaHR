using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.UseCases;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace AriaHR.Modules.Attendance.API.Controllers;

[ApiController]
[Route("api/reports")]
[Authorize]
public class ReportsController : ControllerBase
{
    private readonly IGetIncompleteAttendanceUseCase _getIncompleteAttendanceUseCase;

    public ReportsController(IGetIncompleteAttendanceUseCase getIncompleteAttendanceUseCase)
    {
        _getIncompleteAttendanceUseCase = getIncompleteAttendanceUseCase ?? throw new ArgumentNullException(nameof(getIncompleteAttendanceUseCase));
    }

    [HttpGet("attendance/incomplete")]
    [Authorize(Roles = "CenterManager,SystemAdmin")]
    [ProducesResponseType(typeof(IReadOnlyList<AttendanceRecordDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetIncompleteAttendance(
        [FromQuery] Guid? organizationId,
        [FromQuery] DateOnly? date,
        [FromQuery] DateOnly? startDate,
        [FromQuery] DateOnly? endDate,
        [FromQuery] Guid? employeeId,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _getIncompleteAttendanceUseCase.ExecuteAsync(
                organizationId, date, startDate, endDate, employeeId, cancellationToken);
            return Ok(result);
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
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "دسترسی غیرمجاز",
                Detail = ex.Message
            });
        }
    }
}