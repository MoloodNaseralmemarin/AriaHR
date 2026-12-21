using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.UseCases;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AriaHR.Modules.Attendance.API.Controllers;

[ApiController]
[Route("api/attendance/correction-requests")]
[Authorize]
public class CorrectionRequestsController : ControllerBase
{
    private readonly ISubmitCorrectionRequestUseCase _submit;
    private readonly IGetMyCorrectionRequestsUseCase _my;
    private readonly IGetPendingCorrectionRequestsUseCase _pending;
    private readonly IReviewCorrectionRequestUseCase _review;

    public CorrectionRequestsController(
        ISubmitCorrectionRequestUseCase submit,
        IGetMyCorrectionRequestsUseCase my,
        IGetPendingCorrectionRequestsUseCase pending,
        IReviewCorrectionRequestUseCase review)
    {
        _submit = submit;
        _my = my;
        _pending = pending;
        _review = review;
    }

    [HttpPost]
    [Authorize(Roles = "Employee,CenterManager,SystemAdmin")]
    public async Task<IActionResult> Submit([FromBody] SubmitCorrectionRequestDto request, CancellationToken ct)
    {
        try
        {
            var result = await _submit.ExecuteAsync(request, ct);
            return Ok(result);
        }
        catch (ArgumentException ex) { return BadRequest(new ProblemDetails { Title = "Invalid input", Detail = ex.Message }); }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new ProblemDetails { Title = "Forbidden", Detail = ex.Message }); }
        catch (InvalidOperationException ex) { return BadRequest(new ProblemDetails { Title = "Invalid operation", Detail = ex.Message }); }
        catch (KeyNotFoundException ex) { return NotFound(new ProblemDetails { Title = "Not found", Detail = ex.Message }); }
    }

    [HttpGet("me")]
    public async Task<IActionResult> My(CancellationToken ct)
    {
        try { return Ok(await _my.ExecuteAsync(ct)); }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new ProblemDetails { Title = "Forbidden", Detail = ex.Message }); }
    }

    [HttpGet("pending")]
    [Authorize(Roles = "CenterManager,SystemAdmin")]
    public async Task<IActionResult> Pending([FromQuery] Guid? organizationId, [FromQuery] Guid? centerId, CancellationToken ct)
    {
        try { return Ok(await _pending.ExecuteAsync(organizationId, centerId, ct)); }
        catch (ArgumentException ex) { return BadRequest(new ProblemDetails { Title = "Invalid input", Detail = ex.Message }); }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new ProblemDetails { Title = "Forbidden", Detail = ex.Message }); }
    }

    [HttpPost("{id:guid}/review")]
    [Authorize(Roles = "CenterManager,SystemAdmin")]
    public async Task<IActionResult> Review(Guid id, [FromBody] ReviewCorrectionRequestDto review, CancellationToken ct)
    {
        try
        {
            var result = await _review.ExecuteAsync(id, review, ct);
            return Ok(result);
        }
        catch (ArgumentException ex) { return BadRequest(new ProblemDetails { Title = "Invalid input", Detail = ex.Message }); }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new ProblemDetails { Title = "Forbidden", Detail = ex.Message }); }
        catch (InvalidOperationException ex) { return BadRequest(new ProblemDetails { Title = "Invalid operation", Detail = ex.Message }); }
        catch (KeyNotFoundException ex) { return NotFound(new ProblemDetails { Title = "Not found", Detail = ex.Message }); }
    }
}