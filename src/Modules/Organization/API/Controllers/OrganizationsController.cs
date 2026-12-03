using System.Security.Claims;
using AriaHR.Modules.Organization.Application.DTOs;
using AriaHR.Modules.Organization.Application.UseCases.CreateOrganization;
using AriaHR.Modules.Organization.Application.UseCases.GetDashboardSummary;
using AriaHR.Modules.Organization.Application.UseCases.GetOrganizationById;
using AriaHR.Modules.Organization.Application.UseCases.GetOrganizationCenters;
using AriaHR.Modules.Organization.Application.UseCases.GetOrganizations;
using AriaHR.Modules.Organization.Application.UseCases.UpdateAttendanceMethod;
using AriaHR.Modules.Organization.Application.UseCases.UpdateOrganization;
using AriaHR.Modules.Organization.Application.UseCases.UpdateOrganizationStatus;
using AriaHR.Shared.Enums;
using AriaHR.Modules.Organization.Application.Repositories;
using AriaHR.Modules.Organization.Application.UseCases.GetRecentOrganizations;
using AriaHR.Modules.Organization.Application.UseCases.GetTotalOrganizationsCount;
using AriaHR.Shared.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace AriaHR.Modules.Organization.API.Controllers;

[ApiController]
[Route("api/organizations")]
[Authorize(Roles = "CenterManager,SystemAdmin")]
public class OrganizationsController : ControllerBase
{
    private readonly ICreateOrganizationUseCase _createOrganizationUseCase;
    private readonly IGetTotalOrganizationsCountUseCase _getTotalOrganizationsCountUseCase;
    private readonly IGetOrganizationsDashboardSummaryUseCase _getOrganizationsDashboardSummaryUseCase;
    private readonly IGetRecentOrganizationsUseCase _getRecentOrganizationsUseCase;
    private readonly IGetOrganizationsUseCase? _getOrganizationsUseCase;
    private readonly IGetOrganizationCentersUseCase? _getOrganizationCentersUseCase;
    private readonly IGetOrganizationByIdUseCase? _getOrganizationByIdUseCase;
    private readonly IUpdateOrganizationUseCase? _updateOrganizationUseCase;
    private readonly IUpdateOrganizationStatusUseCase? _updateOrganizationStatusUseCase;
    private readonly IUpdateCenterAttendanceMethodUseCase? _updateCenterAttendanceMethodUseCase;
    private readonly ICurrentUserService? _currentUserService;
    private readonly IOrganizationRepository? _organizationRepository;

    public OrganizationsController(
        ICreateOrganizationUseCase createOrganizationUseCase,
        IGetTotalOrganizationsCountUseCase getTotalOrganizationsCountUseCase,
        IGetOrganizationsDashboardSummaryUseCase getOrganizationsDashboardSummaryUseCase,
        IGetRecentOrganizationsUseCase getRecentOrganizationsUseCase,
        IGetOrganizationsUseCase? getOrganizationsUseCase = null,
        IGetOrganizationCentersUseCase? getOrganizationCentersUseCase = null,
        ICurrentUserService? currentUserService = null,
        IGetOrganizationByIdUseCase? getOrganizationByIdUseCase = null,
        IUpdateOrganizationUseCase? updateOrganizationUseCase = null,
        IUpdateOrganizationStatusUseCase? updateOrganizationStatusUseCase = null,
        IOrganizationRepository? organizationRepository = null,
        IUpdateCenterAttendanceMethodUseCase? updateCenterAttendanceMethodUseCase = null)
    {
        _createOrganizationUseCase = createOrganizationUseCase ?? throw new ArgumentNullException(nameof(createOrganizationUseCase));
        _getTotalOrganizationsCountUseCase = getTotalOrganizationsCountUseCase ?? throw new ArgumentNullException(nameof(getTotalOrganizationsCountUseCase));
        _getOrganizationsDashboardSummaryUseCase = getOrganizationsDashboardSummaryUseCase ?? throw new ArgumentNullException(nameof(getOrganizationsDashboardSummaryUseCase));
        _getRecentOrganizationsUseCase = getRecentOrganizationsUseCase ?? throw new ArgumentNullException(nameof(getRecentOrganizationsUseCase));
        _getOrganizationsUseCase = getOrganizationsUseCase;
        _getOrganizationCentersUseCase = getOrganizationCentersUseCase;
        _getOrganizationByIdUseCase = getOrganizationByIdUseCase;
        _updateOrganizationUseCase = updateOrganizationUseCase;
        _updateOrganizationStatusUseCase = updateOrganizationStatusUseCase;
        _updateCenterAttendanceMethodUseCase = updateCenterAttendanceMethodUseCase;
        _currentUserService = currentUserService;
        _organizationRepository = organizationRepository;
    }

    [HttpGet]
    [Authorize(Roles = "SystemAdmin")]
    [ProducesResponseType(typeof(IEnumerable<OrganizationListItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetOrganizations(CancellationToken cancellationToken)
    {
        if (_getOrganizationsUseCase == null)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, "Service not configured.");
        }

        var result = await _getOrganizationsUseCase.ExecuteAsync(cancellationToken);
        return Ok(result);
    }

    [HttpGet("{organizationId:guid}")]
    [Authorize(Roles = "SystemAdmin")]
    [ProducesResponseType(typeof(OrganizationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetOrganizationById(
        [FromRoute] Guid organizationId,
        CancellationToken cancellationToken)
    {
        if (_getOrganizationByIdUseCase == null)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, "Service not configured.");
        }

        try
        {
            var result = await _getOrganizationByIdUseCase.ExecuteAsync(organizationId, cancellationToken);
            return Ok(result);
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

    [HttpPut("{organizationId:guid}")]
    [Authorize(Roles = "SystemAdmin")]
    [ProducesResponseType(typeof(OrganizationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateOrganization(
        [FromRoute] Guid organizationId,
        [FromBody] UpdateOrganizationRequest request,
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

        Guid currentUserId = _currentUserService?.UserId ?? Guid.Empty;
        if (currentUserId == Guid.Empty)
        {
            var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
            if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out currentUserId))
            {
                return Unauthorized();
            }
        }

        if (_updateOrganizationUseCase == null)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, "Service not configured.");
        }

        try
        {
            var result = await _updateOrganizationUseCase.ExecuteAsync(
                organizationId,
                request,
                currentUserId,
                cancellationToken);

            return Ok(result);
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

    [HttpPatch("{organizationId:guid}/status")]
    [Authorize(Roles = "SystemAdmin")]
    [ProducesResponseType(typeof(OrganizationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateOrganizationStatus(
        [FromRoute] Guid organizationId,
        [FromBody] CenterStatusUpdateRequestDto request,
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

        Guid currentUserId = _currentUserService?.UserId ?? Guid.Empty;
        if (currentUserId == Guid.Empty)
        {
            var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
            if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out currentUserId))
            {
                return Unauthorized();
            }
        }

        if (_updateOrganizationStatusUseCase == null)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, "Service not configured.");
        }

        try
        {
            var result = await _updateOrganizationStatusUseCase.ExecuteAsync(
                organizationId,
                request,
                currentUserId,
                cancellationToken);

            return Ok(result);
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

    [HttpGet("{organizationId:guid}/centers")]
    [Authorize(Roles = "CenterManager,SystemAdmin")]
    [ProducesResponseType(typeof(IEnumerable<BranchListItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetOrganizationCenters(
        [FromRoute] Guid organizationId,
        CancellationToken cancellationToken)
    {
        if (_getOrganizationCentersUseCase == null || _currentUserService == null)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, "Service not configured.");
        }

        bool isSystemAdmin = _currentUserService.IsInRole("SystemAdmin");
        Guid? userOrgId = _currentUserService.OrganizationId;

        try
        {
            var result = await _getOrganizationCentersUseCase.ExecuteAsync(
                organizationId,
                isSystemAdmin,
                userOrgId,
                cancellationToken);

            return Ok(result);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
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

    [HttpGet("dashboard-summary")]
    [Authorize(Roles = "SystemAdmin")]
    [ProducesResponseType(typeof(OrganizationsDashboardSummaryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetDashboardSummary(CancellationToken cancellationToken)
    {
        var result = await _getOrganizationsDashboardSummaryUseCase.ExecuteAsync(cancellationToken);
        return Ok(result);
    }

    [HttpGet("recent")]
    [Authorize(Roles = "SystemAdmin")]
    [ProducesResponseType(typeof(IEnumerable<RecentOrganizationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetRecent(CancellationToken cancellationToken)
    {
        var result = await _getRecentOrganizationsUseCase.ExecuteAsync(cancellationToken);
        return Ok(result);
    }

    [HttpGet("count")]
    [Authorize(Roles = "SystemAdmin")]
    [ProducesResponseType(typeof(OrganizationCountResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetCount(CancellationToken cancellationToken)
    {
        var result = await _getTotalOrganizationsCountUseCase.ExecuteAsync(cancellationToken);
        return Ok(result);
    }

    [HttpPost]
    [Authorize(Roles = "SystemAdmin")]
    [ProducesResponseType(typeof(OrganizationDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Create(
        [FromBody] CreateOrganizationRequest request,
        CancellationToken cancellationToken)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier)
                       ?? User.FindFirstValue("sub");

        if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out var userId))
        {
            return Unauthorized();
        }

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
            var result = await _createOrganizationUseCase.ExecuteAsync(request, userId, cancellationToken);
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

    [HttpGet("{organizationId:guid}/attendance-method")]
    [Authorize(Roles = "CenterManager,SystemAdmin")]
    [ProducesResponseType(typeof(AttendanceMethodResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAttendanceMethod(
        [FromRoute] Guid organizationId,
        CancellationToken cancellationToken)
    {
        if (_organizationRepository == null || _currentUserService == null)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, "Service not configured.");
        }

        bool isSystemAdmin = _currentUserService.IsInRole("SystemAdmin");
        Guid? userOrgId = _currentUserService.OrganizationId;
        if (!isSystemAdmin && (!userOrgId.HasValue || userOrgId.Value != organizationId))
        {
            return Forbid();
        }

        var organization = await _organizationRepository.GetByIdAsync(organizationId, cancellationToken);
        if (organization == null)
        {
            return NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "یافت نشد",
                Detail = "سازمان مورد نظر یافت نشد."
            });
        }

        return Ok(new AttendanceMethodResponseDto
        {
            OrganizationId = organization.Id,
            AttendanceMethod = organization.AttendanceMethod
        });
    }

    [HttpPatch("{organizationId:guid}/attendance-method")]
    [Authorize(Roles = "CenterManager,SystemAdmin")]
    [ProducesResponseType(typeof(AttendanceMethodResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateAttendanceMethod(
        [FromRoute] Guid organizationId,
        [FromBody] UpdateAttendanceMethodRequest request,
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

        if (_updateCenterAttendanceMethodUseCase == null || _currentUserService == null)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, "Service not configured.");
        }

        bool isSystemAdmin = _currentUserService.IsInRole("SystemAdmin");
        Guid? userOrgId = _currentUserService.OrganizationId;
        if (!isSystemAdmin && (!userOrgId.HasValue || userOrgId.Value != organizationId))
        {
            return Forbid();
        }

        try
        {
            var result = await _updateCenterAttendanceMethodUseCase.ExecuteAsync(
                organizationId,
                request.AttendanceMethod,
                _currentUserService.UserId,
                cancellationToken);

            return Ok(result);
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
        catch (ArgumentException ex)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "پیکربندی نامعتبر",
                Detail = ex.Message
            });
        }
    }
}
