using AriaHR.Modules.Requests.Application.DTOs;
using AriaHR.Modules.Requests.Application.UseCases.ActivateLeaveCategory;
using AriaHR.Modules.Requests.Application.UseCases.CreateLeaveCategory;
using AriaHR.Modules.Requests.Application.UseCases.DeactivateLeaveCategory;
using AriaHR.Modules.Requests.Application.UseCases.GetLeaveCategories;
using AriaHR.Modules.Requests.Application.UseCases.GetLeaveCategoryById;
using AriaHR.Modules.Requests.Application.UseCases.UpdateLeaveCategory;
using AriaHR.Shared.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace AriaHR.Modules.Requests.API.Controllers;

[ApiController]
[Route("api/requests/leave-categories")]
[Authorize]
public class LeaveCategoriesController : ControllerBase
{
    private readonly ICreateLeaveCategoryUseCase _createLeaveCategoryUseCase;
    private readonly IGetLeaveCategoriesUseCase _getLeaveCategoriesUseCase;
    private readonly IGetLeaveCategoryByIdUseCase _getLeaveCategoryByIdUseCase;
    private readonly IUpdateLeaveCategoryUseCase _updateLeaveCategoryUseCase;
    private readonly IActivateLeaveCategoryUseCase _activateLeaveCategoryUseCase;
    private readonly IDeactivateLeaveCategoryUseCase _deactivateLeaveCategoryUseCase;
    private readonly ICurrentUserService _currentUserService;

    public LeaveCategoriesController(
        ICreateLeaveCategoryUseCase createLeaveCategoryUseCase,
        IGetLeaveCategoriesUseCase getLeaveCategoriesUseCase,
        IGetLeaveCategoryByIdUseCase getLeaveCategoryByIdUseCase,
        IUpdateLeaveCategoryUseCase updateLeaveCategoryUseCase,
        IActivateLeaveCategoryUseCase activateLeaveCategoryUseCase,
        IDeactivateLeaveCategoryUseCase deactivateLeaveCategoryUseCase,
        ICurrentUserService currentUserService)
    {
        _createLeaveCategoryUseCase = createLeaveCategoryUseCase ?? throw new ArgumentNullException(nameof(createLeaveCategoryUseCase));
        _getLeaveCategoriesUseCase = getLeaveCategoriesUseCase ?? throw new ArgumentNullException(nameof(getLeaveCategoriesUseCase));
        _getLeaveCategoryByIdUseCase = getLeaveCategoryByIdUseCase ?? throw new ArgumentNullException(nameof(getLeaveCategoryByIdUseCase));
        _updateLeaveCategoryUseCase = updateLeaveCategoryUseCase ?? throw new ArgumentNullException(nameof(updateLeaveCategoryUseCase));
        _activateLeaveCategoryUseCase = activateLeaveCategoryUseCase ?? throw new ArgumentNullException(nameof(activateLeaveCategoryUseCase));
        _deactivateLeaveCategoryUseCase = deactivateLeaveCategoryUseCase ?? throw new ArgumentNullException(nameof(deactivateLeaveCategoryUseCase));
        _currentUserService = currentUserService ?? throw new ArgumentNullException(nameof(currentUserService));
    }

    [HttpGet]
    [Authorize(Roles = "CenterManager,SystemAdmin,Employee")]
    [ProducesResponseType(typeof(IEnumerable<LeaveCategoryListItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetLeaveCategories(
        [FromQuery] Guid? organizationId,
        CancellationToken cancellationToken)
    {
        Guid userId = _currentUserService.UserId;
        if (userId == Guid.Empty)
        {
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "احراز هویت نشده",
                Detail = "شناسه کاربر معتبر در توکن یافت نشد.",
                Extensions = { ["errorCode"] = "USER_ID_MISSING" }
            });
        }

        bool isEmployee = _currentUserService.IsInRole("Employee") &&
                          !_currentUserService.IsInRole("CenterManager") &&
                          !_currentUserService.IsInRole("SystemAdmin");
        bool onlyActive = isEmployee;

        Guid targetOrgId;

        if (!_currentUserService.IsInRole("SystemAdmin"))
        {
            var userOrgId = _currentUserService.OrganizationId;
            if (!userOrgId.HasValue || userOrgId.Value == Guid.Empty)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new ProblemDetails
                {
                    Status = StatusCodes.Status403Forbidden,
                    Title = "عدم دسترسی",
                    Detail = "شناسه سازمان کاربر یافت نشد.",
                    Extensions = { ["errorCode"] = "ORGANIZATION_CLAIM_MISSING" }
                });
            }

            if (organizationId.HasValue && organizationId.Value != Guid.Empty && organizationId.Value != userOrgId.Value)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new ProblemDetails
                {
                    Status = StatusCodes.Status403Forbidden,
                    Title = "عدم دسترسی",
                    Detail = "امکان دسترسی به اطلاعات سازمان دیگر وجود ندارد.",
                    Extensions = { ["errorCode"] = "ORGANIZATION_ACCESS_DENIED" }
                });
            }

            targetOrgId = userOrgId.Value;
        }
        else
        {
            targetOrgId = _currentUserService.ResolveOrganizationId(organizationId);
            if (targetOrgId == Guid.Empty)
            {
                return BadRequest(new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "سازمان مشخص نشده است",
                    Detail = "شناسه سازمان معتبر در درخواست یا توکن یافت نشد.",
                    Extensions = { ["errorCode"] = "ORGANIZATION_CLAIM_INVALID" }
                });
            }
        }

        try
        {
            var result = await _getLeaveCategoriesUseCase.ExecuteAsync(targetOrgId, onlyActive, cancellationToken);
            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "ورودی نامعتبر",
                Detail = ex.Message,
                Extensions = { ["errorCode"] = "INVALID_INPUT" }
            });
        }
    }

    [HttpGet("{id:guid}")]
    [Authorize(Roles = "CenterManager,SystemAdmin,Employee")]
    [ProducesResponseType(typeof(LeaveCategoryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetLeaveCategoryById(
        [FromRoute] Guid id,
        CancellationToken cancellationToken)
    {
        Guid userId = _currentUserService.UserId;
        if (userId == Guid.Empty)
        {
            return Unauthorized();
        }

        bool isSystemAdmin = _currentUserService.IsInRole("SystemAdmin");
        Guid userOrgId = _currentUserService.OrganizationId ?? Guid.Empty;

        try
        {
            var result = await _getLeaveCategoryByIdUseCase.ExecuteAsync(
                id,
                userOrgId,
                isSystemAdmin,
                cancellationToken);

            if (result == null)
            {
                return NotFound(new ProblemDetails
                {
                    Status = StatusCodes.Status404NotFound,
                    Title = "یافت نشد",
                    Detail = "دسته‌بندی مرخصی مورد نظر یافت نشد."
                });
            }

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
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }

    [HttpPost]
    [Authorize(Roles = "CenterManager,SystemAdmin")]
    [ProducesResponseType(typeof(LeaveCategoryDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> CreateLeaveCategory(
        [FromBody] CreateLeaveCategoryRequest request,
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

        Guid userId = _currentUserService.UserId;
        if (userId == Guid.Empty)
        {
            return Unauthorized();
        }

        Guid targetOrgId;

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

            targetOrgId = userOrgId.Value;
        }
        else
        {
            targetOrgId = _currentUserService.ResolveOrganizationId(request.OrganizationId);
            if (targetOrgId == Guid.Empty)
            {
                return BadRequest(new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "سازمان مشخص نشده است",
                    Detail = "شناسه سازمان معتبر در درخواست یا توکن یافت نشد."
                });
            }
        }

        try
        {
            var result = await _createLeaveCategoryUseCase.ExecuteAsync(request, targetOrgId, userId, cancellationToken);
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
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "CenterManager,SystemAdmin")]
    [ProducesResponseType(typeof(LeaveCategoryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateLeaveCategory(
        [FromRoute] Guid id,
        [FromBody] UpdateLeaveCategoryRequest request,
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

        Guid userId = _currentUserService.UserId;
        if (userId == Guid.Empty)
        {
            return Unauthorized();
        }

        bool isSystemAdmin = _currentUserService.IsInRole("SystemAdmin");
        Guid userOrgId = _currentUserService.OrganizationId ?? Guid.Empty;

        try
        {
            var result = await _updateLeaveCategoryUseCase.ExecuteAsync(
                id,
                request,
                userId,
                userOrgId,
                isSystemAdmin,
                cancellationToken);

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

    [HttpPatch("{id:guid}/activate")]
    [Authorize(Roles = "CenterManager,SystemAdmin")]
    [ProducesResponseType(typeof(LeaveCategoryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ActivateLeaveCategory(
        [FromRoute] Guid id,
        CancellationToken cancellationToken)
    {
        Guid userId = _currentUserService.UserId;
        if (userId == Guid.Empty)
        {
            return Unauthorized();
        }

        bool isSystemAdmin = _currentUserService.IsInRole("SystemAdmin");
        Guid userOrgId = _currentUserService.OrganizationId ?? Guid.Empty;

        try
        {
            var result = await _activateLeaveCategoryUseCase.ExecuteAsync(
                id,
                userId,
                userOrgId,
                isSystemAdmin,
                cancellationToken);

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
    [Authorize(Roles = "CenterManager,SystemAdmin")]
    [ProducesResponseType(typeof(LeaveCategoryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeactivateLeaveCategory(
        [FromRoute] Guid id,
        [FromBody] DeactivateLeaveCategoryRequest? request,
        CancellationToken cancellationToken)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Reason))
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "ورودی نامعتبر",
                Detail = "دلیل غیرفعال‌سازی دسته‌بندی مرخصی الزامی است."
            });
        }

        Guid userId = _currentUserService.UserId;
        if (userId == Guid.Empty)
        {
            return Unauthorized();
        }

        bool isSystemAdmin = _currentUserService.IsInRole("SystemAdmin");
        Guid userOrgId = _currentUserService.OrganizationId ?? Guid.Empty;

        try
        {
            var result = await _deactivateLeaveCategoryUseCase.ExecuteAsync(
                id,
                request.Reason!,
                userId,
                userOrgId,
                isSystemAdmin,
                cancellationToken);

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
