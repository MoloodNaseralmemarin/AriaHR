using AriaHR.Modules.Attendance.Application;
using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.Exceptions;
using AriaHR.Modules.Attendance.Application.UseCases;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace AriaHR.Modules.Attendance.API.Controllers;

[ApiController]
[Route("api/attendance")]
[Authorize]
public class AttendanceController : ControllerBase
{
    private readonly ICheckInUseCase _checkInUseCase;
    private readonly ICheckOutUseCase _checkOutUseCase;
    private readonly IGetMyAttendanceStatusUseCase _getMyAttendanceStatusUseCase;
    private readonly IGetMyAttendanceHistoryUseCase _getMyAttendanceHistoryUseCase;
    private readonly IGetOrganizationAttendanceUseCase _getOrganizationAttendanceUseCase;
    private readonly IUpdateAttendanceStatusUseCase _updateAttendanceStatusUseCase;
    private readonly IScanAttendanceUseCase _scanAttendanceUseCase;
    private readonly IGetMyAttendanceAuthenticationConfigUseCase? _getMyAttendanceAuthenticationConfigUseCase;
    private readonly IGetMyWorkLocationsUseCase? _getMyWorkLocationsUseCase;
    private readonly IGetMyAttendanceSummaryUseCase? _getMyAttendanceSummaryUseCase;
    private readonly IGetMyDeviceStatusUseCase? _getMyDeviceStatusUseCase;

    public AttendanceController(
        ICheckInUseCase checkInUseCase,
        ICheckOutUseCase checkOutUseCase,
        IGetMyAttendanceStatusUseCase getMyAttendanceStatusUseCase,
        IGetMyAttendanceHistoryUseCase getMyAttendanceHistoryUseCase,
        IGetOrganizationAttendanceUseCase getOrganizationAttendanceUseCase,
        IUpdateAttendanceStatusUseCase updateAttendanceStatusUseCase,
        IScanAttendanceUseCase scanAttendanceUseCase,
        IGetMyAttendanceAuthenticationConfigUseCase? getMyAttendanceAuthenticationConfigUseCase = null,
        IGetMyWorkLocationsUseCase? getMyWorkLocationsUseCase = null,
        IGetMyAttendanceSummaryUseCase? getMyAttendanceSummaryUseCase = null,
        IGetMyDeviceStatusUseCase? getMyDeviceStatusUseCase = null)
    {
        _checkInUseCase = checkInUseCase ?? throw new ArgumentNullException(nameof(checkInUseCase));
        _checkOutUseCase = checkOutUseCase ?? throw new ArgumentNullException(nameof(checkOutUseCase));
        _getMyAttendanceStatusUseCase = getMyAttendanceStatusUseCase ?? throw new ArgumentNullException(nameof(getMyAttendanceStatusUseCase));
        _getMyAttendanceHistoryUseCase = getMyAttendanceHistoryUseCase ?? throw new ArgumentNullException(nameof(getMyAttendanceHistoryUseCase));
        _getOrganizationAttendanceUseCase = getOrganizationAttendanceUseCase ?? throw new ArgumentNullException(nameof(getOrganizationAttendanceUseCase));
        _updateAttendanceStatusUseCase = updateAttendanceStatusUseCase ?? throw new ArgumentNullException(nameof(updateAttendanceStatusUseCase));
        _scanAttendanceUseCase = scanAttendanceUseCase ?? throw new ArgumentNullException(nameof(scanAttendanceUseCase));
        _getMyAttendanceAuthenticationConfigUseCase = getMyAttendanceAuthenticationConfigUseCase;
        _getMyWorkLocationsUseCase = getMyWorkLocationsUseCase;
        _getMyAttendanceSummaryUseCase = getMyAttendanceSummaryUseCase;
        _getMyDeviceStatusUseCase = getMyDeviceStatusUseCase;
    }

    /// <summary>
    /// Work locations the signed-in employee can select for attendance registration.
    /// Returns only active work locations of the employee's own center, with their coordinates, allowed radius,
    /// verification mode (<c>GPS_ONLY</c> or <c>QR_CODE_AND_GPS</c>) and QR configuration status.
    /// The returned <c>workLocationId</c> must be sent with the attendance request; the server re-validates it.
    /// </summary>
    [HttpGet("work-locations")]
    [ProducesResponseType(typeof(IReadOnlyList<AvailableWorkLocationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetMyWorkLocations(CancellationToken cancellationToken)
    {
        if (_getMyWorkLocationsUseCase == null)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, "Service not configured.");
        }

        try
        {
            var result = await _getMyWorkLocationsUseCase.ExecuteAsync(cancellationToken);
            return Ok(result);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "دسترسی غیرمجاز",
                Detail = ex.Message
            });
        }
        catch (InvalidOperationException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "محل کار",
                Detail = ex.Message
            });
        }
    }

    [HttpGet("authentication-config")]
    [ProducesResponseType(typeof(AttendanceAuthenticationConfigDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    /// <summary>
    /// Attendance verification configuration of the signed-in employee's work locations.
    /// The employee page uses it to render GPS only, or GPS followed by a QR scan. The mode is read from the
    /// work locations only: there is no center-level fallback.
    /// </summary>
    public async Task<IActionResult> GetAuthenticationConfig(CancellationToken cancellationToken)
    {
        if (_getMyAttendanceAuthenticationConfigUseCase == null)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, "Service not configured.");
        }

        try
        {
            var result = await _getMyAttendanceAuthenticationConfigUseCase.ExecuteAsync(cancellationToken);
            return Ok(result);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "دسترسی غیرمجاز",
                Detail = ex.Message
            });
        }
        catch (InvalidOperationException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "پیکربندی حضور",
                Detail = ex.Message
            });
        }
    }

    [HttpGet("device-status")]
    [ProducesResponseType(typeof(DeviceStatusDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    /// <summary>
    /// Returns the approval status of the signed-in employee's current attendance device.
    /// Device identity is resolved on the server from the authenticated user; client-supplied device identifiers are not trusted.
    /// </summary>
    public async Task<IActionResult> GetDeviceStatus(CancellationToken cancellationToken)
    {
        if (_getMyDeviceStatusUseCase == null)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, "Service not configured.");
        }

        try
        {
            var result = await _getMyDeviceStatusUseCase.ExecuteAsync(cancellationToken);
            return Ok(result);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "دسترسی غیرمجاز",
                Detail = ex.Message
            });
        }
    }

    [HttpPost("scan")]
    [ProducesResponseType(typeof(AttendanceScanResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(AttendanceScanResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(AttendanceScanResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(AttendanceScanResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(AttendanceScanResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(AttendanceScanResponse), StatusCodes.Status409Conflict)]
    /// <summary>
    /// Registers check-in or check-out for the selected work location.
    /// Employee identity is resolved from JWT claims. <c>workLocationId</c> is required and is authorized against
    /// the employee's center; the verification mode, GPS reading, QR token, radius and shift rules of that exact
    /// location are validated server-side. A QR token of another location is rejected.
    /// </summary>
    public async Task<IActionResult> Scan(
        [FromBody] ScanAttendanceRequest request,
        CancellationToken cancellationToken)
    {
        if (request == null)
        {
            return BadRequest(AttendanceScanResponse.Fail(
                AttendanceErrorCodes.InvalidRequest,
                "درخواست ارسال شده معتبر نمی‌باشد."));
        }

        try
        {
            var result = await _scanAttendanceUseCase.ExecuteAsync(request, cancellationToken);
            return Ok(result);
        }
        catch (AttendanceScanException ex)
        {
            return StatusCode(ex.StatusCode, AttendanceScanResponse.Fail(ex.Code, ex.Message, ex.Data));
        }
        catch (LeaveRestrictionException ex)
        {
            return BadRequest(AttendanceScanResponse.Fail(ex.ErrorCode, ex.Message));
        }
        catch (UnauthorizedAccessException ex)
        {
            return Unauthorized(AttendanceScanResponse.Fail(AttendanceErrorCodes.EmployeeNotAuthorized, ex.Message));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(AttendanceScanResponse.Fail(AttendanceErrorCodes.InvalidRequest, ex.Message));
        }
    }

    [HttpPost("check-in")]
    [ProducesResponseType(typeof(AttendanceRecordDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> CheckIn(
        [FromBody] CheckInRequest request,
        CancellationToken cancellationToken)
    {
        if (request == null)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "ورودی نامعتبر",
                Detail = "درخواست ارسال شده معتبر نمی‌باشد."
            });
        }

        try
        {
            var result = await _checkInUseCase.ExecuteAsync(request, cancellationToken);
            return StatusCode(StatusCodes.Status201Created, result);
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
        catch (AttendanceScanException ex)
        {
            return StatusCode(ex.StatusCode, new ProblemDetails
            {
                Status = ex.StatusCode,
                Title = "احراز هویت حضور ناموفق",
                Detail = ex.Message,
                Extensions = { ["errorCode"] = ex.Code }
            });
        }
        catch (LeaveRestrictionException ex)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "خطای مرخصی",
                Detail = ex.Message,
                Extensions = { ["errorCode"] = ex.ErrorCode }
            });
        }
        catch (InvalidOperationException ex)
        {
            var problemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "خطای کسب و کار",
                Detail = ex.Message
            };

            if (ex.Message.Contains("مرخصی"))
            {
                problemDetails.Extensions["errorCode"] = LeaveRestrictionException.DefaultErrorCode;
            }

            return BadRequest(problemDetails);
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

    [HttpPost("check-out")]
    [ProducesResponseType(typeof(AttendanceRecordDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> CheckOut(
        [FromBody] CheckOutRequest request,
        CancellationToken cancellationToken)
    {
        if (request == null)
        {
            request = new CheckOutRequest();
        }

        try
        {
            var result = await _checkOutUseCase.ExecuteAsync(request, cancellationToken);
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
        catch (AttendanceScanException ex)
        {
            return StatusCode(ex.StatusCode, new ProblemDetails
            {
                Status = ex.StatusCode,
                Title = "احراز هویت حضور ناموفق",
                Detail = ex.Message,
                Extensions = { ["errorCode"] = ex.Code }
            });
        }
        catch (LeaveRestrictionException ex)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "خطای مرخصی",
                Detail = ex.Message,
                Extensions = { ["errorCode"] = ex.ErrorCode }
            });
        }
        catch (InvalidOperationException ex)
        {
            var problemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "خطای کسب و کار",
                Detail = ex.Message
            };

            if (ex.Message.Contains("مرخصی"))
            {
                problemDetails.Extensions["errorCode"] = LeaveRestrictionException.DefaultErrorCode;
            }

            return BadRequest(problemDetails);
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

    [HttpGet("current")]
    [ProducesResponseType(typeof(AttendanceRecordDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetCurrentStatus(CancellationToken cancellationToken)
    {
        var result = await _getMyAttendanceStatusUseCase.ExecuteAsync(cancellationToken);
        if (result == null)
        {
            return NoContent();
        }

        return Ok(result);
    }

    [HttpGet("my")]
    [ProducesResponseType(typeof(IReadOnlyList<AttendanceRecordDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetMyHistory(
        [FromQuery] DateOnly? startDate,
        [FromQuery] DateOnly? endDate,
        CancellationToken cancellationToken)
    {
        var result = await _getMyAttendanceHistoryUseCase.ExecuteAsync(startDate, endDate, cancellationToken);
        return Ok(result);
    }

    [HttpGet("my/summary")]
    [ProducesResponseType(typeof(IReadOnlyList<DailyAttendanceSummaryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetMySummary(
        [FromQuery] DateOnly? startDate,
        [FromQuery] DateOnly? endDate,
        CancellationToken cancellationToken)
    {
        if (_getMyAttendanceSummaryUseCase == null)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, "Service not configured.");
        }

        var result = await _getMyAttendanceSummaryUseCase.ExecuteAsync(startDate, endDate, cancellationToken);
        return Ok(result);
    }

    [HttpGet]
    [Authorize(Roles = "CenterManager,SystemAdmin")]
    [ProducesResponseType(typeof(IReadOnlyList<AttendanceRecordDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetOrganizationAttendance(
        [FromQuery] Guid? organizationId,
        [FromQuery] DateOnly? startDate,
        [FromQuery] DateOnly? endDate,
        [FromQuery] Guid? employeeId,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _getOrganizationAttendanceUseCase.ExecuteAsync(
                organizationId, startDate, endDate, employeeId, cancellationToken);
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

    [HttpPatch("{id}/status")]
    [Authorize(Roles = "CenterManager,SystemAdmin")]
    [ProducesResponseType(typeof(AttendanceRecordDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateStatus(
        [FromRoute] Guid id,
        [FromBody] UpdateAttendanceStatusRequest request,
        CancellationToken cancellationToken)
    {
        if (id == Guid.Empty || request == null)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "ورودی نامعتبر",
                Detail = "شناسه و اطلاعات ویرایش وضعیت الزامی است."
            });
        }

        try
        {
            var result = await _updateAttendanceStatusUseCase.ExecuteAsync(id, request, cancellationToken);
            return Ok(result);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "رکورد یافت نشد",
                Detail = ex.Message
            });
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
