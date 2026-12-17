using System.Security.Claims;
using AriaHR.Modules.Organization.Application.DTOs;
using AriaHR.Modules.Organization.Application.Services;
using AriaHR.Modules.Organization.Application.UseCases;
using AriaHR.Shared.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace AriaHR.Modules.Organization.API.Controllers;

/// <summary>
/// Controller for managing device replacement requests.
/// Employees can submit requests, center managers can approve/reject them.
/// </summary>
[ApiController]
[Route("api/organizations/device-replacement-requests")]
[Authorize(Roles = "CenterManager,SystemAdmin,Employee")]
public class DeviceReplacementRequestsController : ControllerBase
{
    private readonly ISubmitDeviceReplacementRequestUseCase _submitRequestUseCase;
    private readonly IGetDeviceReplacementRequestHistoryUseCase _historyUseCase;
    private readonly ICancelDeviceReplacementRequestUseCase _cancelRequestUseCase;
    private readonly IApproveDeviceReplacementRequestUseCase _approveRequestUseCase;
    private readonly IRejectDeviceReplacementRequestUseCase _rejectRequestUseCase;
    private readonly ICurrentUserService _currentUserService;
    private readonly IEmployeeLookupService _employeeLookupService;

    public DeviceReplacementRequestsController(
        ISubmitDeviceReplacementRequestUseCase submitRequestUseCase,
        IGetDeviceReplacementRequestHistoryUseCase historyUseCase,
        ICancelDeviceReplacementRequestUseCase cancelRequestUseCase,
        IApproveDeviceReplacementRequestUseCase approveRequestUseCase,
        IRejectDeviceReplacementRequestUseCase rejectRequestUseCase,
        ICurrentUserService currentUserService,
        IEmployeeLookupService employeeLookupService)
    {
        _submitRequestUseCase = submitRequestUseCase ?? throw new ArgumentNullException(nameof(submitRequestUseCase));
        _historyUseCase = historyUseCase ?? throw new ArgumentNullException(nameof(historyUseCase));
        _cancelRequestUseCase = cancelRequestUseCase ?? throw new ArgumentNullException(nameof(cancelRequestUseCase));
        _approveRequestUseCase = approveRequestUseCase ?? throw new ArgumentNullException(nameof(approveRequestUseCase));
        _rejectRequestUseCase = rejectRequestUseCase ?? throw new ArgumentNullException(nameof(rejectRequestUseCase));
        _currentUserService = currentUserService ?? throw new ArgumentNullException(nameof(currentUserService));
        _employeeLookupService = employeeLookupService ?? throw new ArgumentNullException(nameof(employeeLookupService));
    }

    /// <summary>
    /// Employee submits a device replacement request.
    /// The current registered device remains active until the request is approved.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(DeviceReplacementRequestDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> SubmitRequest(
        [FromBody] SubmitDeviceReplacementRequestDto request,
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
            var result = await _submitRequestUseCase.ExecuteAsync(request, cancellationToken);
            return CreatedAtAction(nameof(SubmitRequest), new { id = result.Id }, result);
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
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "خطا",
                Detail = ex.Message
            });
        }
    }

    /// <summary>
    /// Center manager gets pending device replacement requests for their center.
    /// </summary>
    [HttpGet("pending")]
    [Authorize(Roles = "CenterManager,SystemAdmin")]
    [ProducesResponseType(typeof(IReadOnlyList<DeviceReplacementRequestDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetPendingRequests(
        [FromQuery] Guid? centerId,
        CancellationToken cancellationToken)
    {
        var userId = _currentUserService.UserId;
        if (userId == Guid.Empty)
        {
            return Unauthorized();
        }

        Guid? managerOrgId = null;
        if (_currentUserService.IsInRole("SystemAdmin"))
        {
            if (centerId.HasValue && centerId.Value != Guid.Empty)
            {
                managerOrgId = centerId.Value;
            }
            else if (_currentUserService.OrganizationId.HasValue && _currentUserService.OrganizationId.Value != Guid.Empty)
            {
                managerOrgId = _currentUserService.OrganizationId.Value;
            }
        }
        else if (_currentUserService.IsInRole("CenterManager"))
        {
            managerOrgId = _currentUserService.OrganizationId;
        }

        var result = await _historyUseCase.GetPendingRequestsAsync(managerOrgId ?? Guid.Empty, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Get details of a specific replacement request.
    /// </summary>
    [HttpGet("{requestId:guid}")]
    [ProducesResponseType(typeof(DeviceReplacementRequestDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetRequestDetails(
        [FromRoute] Guid requestId,
        CancellationToken cancellationToken)
    {
        var userId = _currentUserService.UserId;
        if (userId == Guid.Empty)
        {
            return Unauthorized();
        }

        var result = await _historyUseCase.GetRequestDetailsAsync(requestId, cancellationToken);
        if (result == null)
        {
            return NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "درخواست یافت نشد",
                Detail = "درخواست تغییر دستگاه با شناسه مشخص شده یافت نشد."
            });
        }

        if (!_currentUserService.IsInRole("SystemAdmin"))
        {
            if (result.OrganizationId != _currentUserService.OrganizationId)
            {
                return Forbid();
            }
        }

        return Ok(result);
    }

    /// <summary>
    /// Center manager approves a device replacement request.
    /// </summary>
    [HttpPost("{requestId:guid}/approve")]
    [Authorize(Roles = "CenterManager,SystemAdmin")]
    [ProducesResponseType(typeof(DeviceReplacementRequestDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ApproveRequest(
        [FromRoute] Guid requestId,
        [FromBody] ApproveDeviceReplacementRequestDto request,
        CancellationToken cancellationToken)
    {
        if (request == null)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "ورودی نامعتبر",
                Detail = "ویژگی‌های درخواست الزامی است."
            });
        }

        var userId = _currentUserService.UserId;
        if (userId == Guid.Empty)
        {
            return Unauthorized();
        }

        try
        {
            var result = await _approveRequestUseCase.ExecuteAsync(new ApproveDeviceReplacementRequestDto
            {
                RequestId = requestId,
                NewDeviceId = request.NewDeviceId
            }, cancellationToken);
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
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "خطا",
                Detail = ex.Message
            });
        }
    }

    /// <summary>
    /// Center manager rejects a device replacement request.
    /// </summary>
    [HttpPost("{requestId:guid}/reject")]
    [Authorize(Roles = "CenterManager,SystemAdmin")]
    [ProducesResponseType(typeof(DeviceReplacementRequestDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> RejectRequest(
        [FromRoute] Guid requestId,
        [FromBody] RejectDeviceReplacementRequestDto request,
        CancellationToken cancellationToken)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.RejectionReason))
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "ورودی نامعتبر",
                Detail = "ویژگی‌های رد درخواست الزامی است."
            });
        }

        var userId = _currentUserService.UserId;
        if (userId == Guid.Empty)
        {
            return Unauthorized();
        }

        try
        {
            var result = await _rejectRequestUseCase.ExecuteAsync(new RejectDeviceReplacementRequestDto
            {
                RequestId = requestId,
                RejectionReason = request.RejectionReason
            }, cancellationToken);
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
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "خطا",
                Detail = ex.Message
            });
        }
    }

    /// <summary>
    /// Employee cancels their pending replacement request.
    /// </summary>
    [HttpPost("{requestId:guid}/cancel")]
    [Authorize(Roles = "CenterManager,SystemAdmin,Employee")]
    [ProducesResponseType(typeof(DeviceReplacementRequestDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> CancelRequest(
        [FromRoute] Guid requestId,
        CancellationToken cancellationToken)
    {
        var userId = _currentUserService.UserId;
        if (userId == Guid.Empty)
        {
            return Unauthorized();
        }

        try
        {
            var result = await _cancelRequestUseCase.ExecuteAsync(requestId, userId, cancellationToken);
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
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "خطا",
                Detail = ex.Message
            });
        }
    }

    /// <summary>
    /// Get replacement request history for an employee.
    /// </summary>
    [HttpGet("employee/{employeeId:guid}")]
    [Authorize(Roles = "CenterManager,SystemAdmin,Employee")]
    [ProducesResponseType(typeof(IReadOnlyList<DeviceReplacementRequestDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetEmployeeRequestHistory(
        [FromRoute] Guid employeeId,
        [FromQuery] Guid? centerId,
        CancellationToken cancellationToken)
    {
        var userId = _currentUserService.UserId;
        if (userId == Guid.Empty)
        {
            return Unauthorized();
        }

        if (_currentUserService.IsInRole("SystemAdmin"))
        {
            var requestedCenter = centerId ?? _currentUserService.OrganizationId ?? Guid.Empty;
            var result = await _historyUseCase.GetEmployeeHistoryAsync(employeeId, requestedCenter, cancellationToken);
            return Ok(result);
        }

        if (_currentUserService.IsInRole("CenterManager"))
        {
            // Manager can only see history inside the manager's own center.
            var managerCenter = _currentUserService.OrganizationId;
            if (!managerCenter.HasValue || managerCenter.Value == Guid.Empty)
            {
                return Forbid();
            }

            var result = await _historyUseCase.GetEmployeeHistoryAsync(employeeId, managerCenter.Value, cancellationToken);
            return Ok(result);
        }

        // Employee can only see their own history. The claim carries the user id,
        // so resolve the real employee id and center from the lookup service.
        var employeeDetails = await _employeeLookupService.GetEmployeeDetailsByUserIdAsync(userId, cancellationToken);
        if (!employeeDetails.HasValue)
        {
            return Forbid();
        }

        var (ownEmployeeId, ownOrganizationId) = employeeDetails.Value;
        if (ownEmployeeId != employeeId)
        {
            return Forbid();
        }

        var history = await _historyUseCase.GetEmployeeHistoryAsync(ownEmployeeId, ownOrganizationId, cancellationToken);
        return Ok(history);
    }
}