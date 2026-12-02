using AriaHR.Modules.Scheduling.Application.DTOs;
using AriaHR.Modules.Scheduling.Application.UseCases.ActivateShift;
using AriaHR.Modules.Scheduling.Application.UseCases.DeactivateShift;
using AriaHR.Modules.Scheduling.Application.UseCases.DefineShift;
using AriaHR.Modules.Scheduling.Application.UseCases.GetActiveShifts;
using AriaHR.Modules.Scheduling.Application.UseCases.GetShiftById;
using AriaHR.Modules.Scheduling.Application.UseCases.UpdateShift;
using AriaHR.Shared.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace AriaHR.Modules.Scheduling.API.Controllers;

[ApiController]
[Route("api/scheduling/shifts")]
[Authorize(Roles = "CenterManager,SystemAdmin")]
public class ShiftsController : ControllerBase
{
    private readonly IDefineShiftUseCase _defineShiftUseCase;
    private readonly IGetActiveShiftsUseCase _getActiveShiftsUseCase;
    private readonly IGetShiftByIdUseCase _getShiftByIdUseCase;
    private readonly IUpdateShiftUseCase _updateShiftUseCase;
    private readonly IActivateShiftUseCase _activateShiftUseCase;
    private readonly IDeactivateShiftUseCase _deactivateShiftUseCase;
    private readonly ICurrentUserService _currentUserService;

    public ShiftsController(
        IDefineShiftUseCase defineShiftUseCase,
        IGetActiveShiftsUseCase getActiveShiftsUseCase,
        IGetShiftByIdUseCase getShiftByIdUseCase,
        IUpdateShiftUseCase updateShiftUseCase,
        IActivateShiftUseCase activateShiftUseCase,
        IDeactivateShiftUseCase deactivateShiftUseCase,
        ICurrentUserService currentUserService)
    {
        _defineShiftUseCase = defineShiftUseCase ?? throw new ArgumentNullException(nameof(defineShiftUseCase));
        _getActiveShiftsUseCase = getActiveShiftsUseCase ?? throw new ArgumentNullException(nameof(getActiveShiftsUseCase));
        _getShiftByIdUseCase = getShiftByIdUseCase ?? throw new ArgumentNullException(nameof(getShiftByIdUseCase));
        _updateShiftUseCase = updateShiftUseCase ?? throw new ArgumentNullException(nameof(updateShiftUseCase));
        _activateShiftUseCase = activateShiftUseCase ?? throw new ArgumentNullException(nameof(activateShiftUseCase));
        _deactivateShiftUseCase = deactivateShiftUseCase ?? throw new ArgumentNullException(nameof(deactivateShiftUseCase));
        _currentUserService = currentUserService ?? throw new ArgumentNullException(nameof(currentUserService));
    }

    [HttpPost]
    public async Task<IActionResult> DefineShift(
        [FromBody] DefineShiftRequest request,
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

        if (!_currentUserService.IsInRole("SystemAdmin"))
        {
            var userOrgId = _currentUserService.OrganizationId;
            if (!userOrgId.HasValue || userOrgId.Value == Guid.Empty)
            {
                return Forbid();
            }

            if (request.OrganizationId.HasValue && request.OrganizationId.Value != Guid.Empty && request.OrganizationId.Value != userOrgId.Value)
            {
                return Forbid();
            }
        }

        Guid orgId = _currentUserService.ResolveOrganizationId(request.OrganizationId);
        if (orgId == Guid.Empty)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "سازمان مشخص نشده است",
                Detail = "شناسه سازمان معتبر در توکن یا درخواست یافت نشد."
            });
        }

        try
        {
            var result = await _defineShiftUseCase.ExecuteAsync(request, orgId, cancellationToken);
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
        catch (InvalidOperationException ex)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "خطای کسب و کار",
                Detail = ex.Message
            });
        }
    }

    [HttpGet]
    public async Task<IActionResult> GetActiveShifts(
        [FromQuery] Guid? organizationId,
        CancellationToken cancellationToken)
    {
        if (!_currentUserService.IsInRole("SystemAdmin"))
        {
            var userOrgId = _currentUserService.OrganizationId;
            if (!userOrgId.HasValue || userOrgId.Value == Guid.Empty)
            {
                return Forbid();
            }

            if (organizationId.HasValue && organizationId.Value != Guid.Empty && organizationId.Value != userOrgId.Value)
            {
                return Forbid();
            }
        }

        Guid orgId = _currentUserService.ResolveOrganizationId(organizationId);
        if (orgId == Guid.Empty)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "سازمان مشخص نشده است",
                Detail = "شناسه سازمان معتبر در توکن یا درخواست یافت نشد."
            });
        }

        var result = await _getActiveShiftsUseCase.ExecuteAsync(orgId, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetShiftById(Guid id, CancellationToken cancellationToken)
    {
        if (!_currentUserService.IsInRole("SystemAdmin"))
        {
            var userOrgId = _currentUserService.OrganizationId;
            if (!userOrgId.HasValue || userOrgId.Value == Guid.Empty)
            {
                return Forbid();
            }
        }

        Guid orgId = _currentUserService.ResolveOrganizationId(null);
        var result = await _getShiftByIdUseCase.ExecuteAsync(id, orgId, cancellationToken);
        if (result == null)
        {
            return NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "شیفت یافت نشد",
                Detail = "شیفت مورد نظر با این مشخصات یافت نشد."
            });
        }

        return Ok(result);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> UpdateShift(Guid id, [FromBody] UpdateShiftRequest request, CancellationToken cancellationToken)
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

        if (!_currentUserService.IsInRole("SystemAdmin"))
        {
            var userOrgId = _currentUserService.OrganizationId;
            if (!userOrgId.HasValue || userOrgId.Value == Guid.Empty)
            {
                return Forbid();
            }

            if (request.OrganizationId.HasValue && request.OrganizationId.Value != Guid.Empty && request.OrganizationId.Value != userOrgId.Value)
            {
                return Forbid();
            }
        }

        Guid orgId = _currentUserService.ResolveOrganizationId(request.OrganizationId);
        if (orgId == Guid.Empty)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "سازمان مشخص نشده است",
                Detail = "شناسه سازمان معتبر در توکن یا درخواست یافت نشد."
            });
        }

        try
        {
            var result = await _updateShiftUseCase.ExecuteAsync(id, request, orgId, cancellationToken);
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
        catch (KeyNotFoundException ex)
        {
            return NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "یافت نشد",
                Detail = ex.Message
            });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "خطای کسب و کار",
                Detail = ex.Message
            });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }

    [HttpPatch("{id:guid}/activate")]
    public async Task<IActionResult> ActivateShift(Guid id, CancellationToken cancellationToken)
    {
        if (!_currentUserService.IsInRole("SystemAdmin"))
        {
            var userOrgId = _currentUserService.OrganizationId;
            if (!userOrgId.HasValue || userOrgId.Value == Guid.Empty)
            {
                return Forbid();
            }
        }

        Guid orgId = _currentUserService.ResolveOrganizationId(null);
        Guid userId = _currentUserService.UserId;

        try
        {
            var result = await _activateShiftUseCase.ExecuteAsync(id, userId, orgId, cancellationToken);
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
        catch (KeyNotFoundException ex)
        {
            return NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "یافت نشد",
                Detail = ex.Message
            });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }

    [HttpPatch("{id:guid}/deactivate")]
    public async Task<IActionResult> DeactivateShift(Guid id, [FromBody] DeactivateShiftRequest? request, CancellationToken cancellationToken)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Reason))
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "ورودی نامعتبر",
                Detail = "دلیل غیرفعال‌سازی شیفت الزامی است."
            });
        }

        if (!_currentUserService.IsInRole("SystemAdmin"))
        {
            var userOrgId = _currentUserService.OrganizationId;
            if (!userOrgId.HasValue || userOrgId.Value == Guid.Empty)
            {
                return Forbid();
            }
        }

        Guid orgId = _currentUserService.ResolveOrganizationId(null);
        Guid userId = _currentUserService.UserId;

        try
        {
            var result = await _deactivateShiftUseCase.ExecuteAsync(id, request.Reason, userId, orgId, cancellationToken);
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
        catch (KeyNotFoundException ex)
        {
            return NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "یافت نشد",
                Detail = ex.Message
            });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }
}
