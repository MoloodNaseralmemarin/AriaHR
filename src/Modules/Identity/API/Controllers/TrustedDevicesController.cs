using System.Security.Claims;
using AriaHR.Modules.Identity.Application.DTOs;
using AriaHR.Modules.Identity.Application.UseCases;
using AriaHR.Shared.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace AriaHR.Modules.Identity.API.Controllers;

public class RegisterTrustedDeviceRequest
{
    public string DeviceIdentifier { get; set; } = string.Empty;
    public string Platform { get; set; } = string.Empty;
    public string PublicKey { get; set; } = string.Empty;
    public string KeyAlgorithm { get; set; } = string.Empty;
    public string? DeviceName { get; set; }
}

public class TrustedDeviceActionRequest
{
    public string? Reason { get; set; }
}

public class IssueDeviceChallengeRequest
{
    public string Purpose { get; set; } = "Attendance";
    public int TtlSeconds { get; set; } = 60;
}

public class IssueDeviceChallengeByIdentifierRequest
{
    public string DeviceIdentifier { get; set; } = string.Empty;
    public string? PublicKey { get; set; }
    public string? KeyAlgorithm { get; set; }
    public string? Platform { get; set; }
    public string? DeviceName { get; set; }
    public int TtlSeconds { get; set; } = 60;
}

[ApiController]
[Route("api/trusted-devices")]
[Authorize]
public class TrustedDevicesController : ControllerBase
{
    private readonly RegisterTrustedDeviceUseCase _registerTrustedDeviceUseCase;
    private readonly ActivateTrustedDeviceUseCase _activateTrustedDeviceUseCase;
    private readonly DeactivateTrustedDeviceUseCase _deactivateTrustedDeviceUseCase;
    private readonly RevokeTrustedDeviceUseCase _revokeTrustedDeviceUseCase;
    private readonly IssueDeviceChallengeUseCase _issueDeviceChallengeUseCase;
    private readonly ICurrentUserService? _currentUserService;
    private readonly IEmployeeLookupService? _employeeLookupService;
    private readonly IGetMyTrustedDevicesUseCase? _getMyTrustedDevicesUseCase;

    public TrustedDevicesController(
        RegisterTrustedDeviceUseCase registerTrustedDeviceUseCase,
        ActivateTrustedDeviceUseCase activateTrustedDeviceUseCase,
        DeactivateTrustedDeviceUseCase deactivateTrustedDeviceUseCase,
        RevokeTrustedDeviceUseCase revokeTrustedDeviceUseCase,
        IssueDeviceChallengeUseCase issueDeviceChallengeUseCase,
        ICurrentUserService? currentUserService = null,
        IEmployeeLookupService? employeeLookupService = null,
        IGetMyTrustedDevicesUseCase? getMyTrustedDevicesUseCase = null)
    {
        _registerTrustedDeviceUseCase = registerTrustedDeviceUseCase ?? throw new ArgumentNullException(nameof(registerTrustedDeviceUseCase));
        _activateTrustedDeviceUseCase = activateTrustedDeviceUseCase ?? throw new ArgumentNullException(nameof(activateTrustedDeviceUseCase));
        _deactivateTrustedDeviceUseCase = deactivateTrustedDeviceUseCase ?? throw new ArgumentNullException(nameof(deactivateTrustedDeviceUseCase));
        _revokeTrustedDeviceUseCase = revokeTrustedDeviceUseCase ?? throw new ArgumentNullException(nameof(revokeTrustedDeviceUseCase));
        _issueDeviceChallengeUseCase = issueDeviceChallengeUseCase ?? throw new ArgumentNullException(nameof(issueDeviceChallengeUseCase));
        _currentUserService = currentUserService;
        _employeeLookupService = employeeLookupService;
        _getMyTrustedDevicesUseCase = getMyTrustedDevicesUseCase;
    }

    /// <summary>
    /// Registers the current device as the employee's active device. No manager approval is required.
    /// The response contains only the device id and status; key material and identifier hashes are never returned.
    /// </summary>
    [HttpPost]
    [Authorize(Policy = "EmployeePolicy")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Register(
        [FromBody] RegisterTrustedDeviceRequest request,
        CancellationToken cancellationToken)
    {
        if (request == null ||
            string.IsNullOrWhiteSpace(request.DeviceIdentifier) ||
            string.IsNullOrWhiteSpace(request.Platform) ||
            string.IsNullOrWhiteSpace(request.PublicKey) ||
            string.IsNullOrWhiteSpace(request.KeyAlgorithm))
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "ورودی نامعتبر",
                Detail = "فیلدهای الزامی دستگاه ارسال نشده است."
            });
        }

        var userId = ResolveCurrentUserId();
        if (!userId.HasValue)
        {
            return Unauthorized();
        }

        if (_employeeLookupService == null)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "سرویس جستجوی کارمند در دسترس نیست",
                Detail = "Employee lookup service is not configured."
            });
        }

        var details = await _employeeLookupService.GetEmployeeDetailsByUserIdAsync(userId.Value, cancellationToken);
        if (details == null)
        {
            return Forbid();
        }

        try
        {
            var device = await _registerTrustedDeviceUseCase.ExecuteAsync(
                userId.Value,
                details.Value.EmployeeId,
                details.Value.OrganizationId,
                request.DeviceIdentifier,
                request.Platform,
                request.PublicKey,
                request.KeyAlgorithm,
                request.DeviceName,
                cancellationToken);

            return StatusCode(StatusCodes.Status201Created, new { id = device.Id, status = device.Status });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "ورودی نامعتبر",
                Detail = ex.Message,
                Extensions = { ["errorCode"] = "INVALID_REQUEST" }
            });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "خطای کسب و کار",
                Detail = ex.Message,
                Extensions = { ["errorCode"] = "DEVICE_ALREADY_BOUND" }
            });
        }
    }

    /// <summary>
    /// Issues a single-use attendance challenge for the client device identifier. For a new device the
    /// request must include the public key (PEM) and key algorithm (RS256 or ES256). No device is created
    /// until the first attendance operation succeeds.
    /// </summary>
    [HttpPost("challenge")]
    [Authorize(Policy = "EmployeePolicy")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> IssueChallengeForDevice(
        [FromBody] IssueDeviceChallengeByIdentifierRequest? request,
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

        var userId = ResolveCurrentUserId();
        if (!userId.HasValue)
        {
            return Unauthorized();
        }

        if (_employeeLookupService == null)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "سرویس جستجوی کارمند در دسترس نیست",
                Detail = "Employee lookup service is not configured."
            });
        }

        var details = await _employeeLookupService.GetEmployeeDetailsByUserIdAsync(userId.Value, cancellationToken);
        if (details == null)
        {
            return Forbid();
        }

        try
        {
            var (challengeId, nonce) = await _issueDeviceChallengeUseCase.IssueChallengeAsync(
                request.DeviceIdentifier,
                request.PublicKey,
                request.KeyAlgorithm,
                request.Platform,
                request.DeviceName,
                userId.Value,
                details.Value.EmployeeId,
                details.Value.OrganizationId,
                request.TtlSeconds,
                cancellationToken);

            return Ok(new { challengeId, nonce });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "ورودی نامعتبر",
                Detail = ex.Message,
                Extensions = { ["errorCode"] = "INVALID_REQUEST" }
            });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "خطای کسب و کار",
                Detail = ex.Message,
                Extensions = { ["errorCode"] = "DEVICE_INVALID" }
            });
        }
    }

    [HttpPost("{deviceId:guid}/activate")]
    [Authorize(Policy = "CenterManagerPolicy")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Activate(
        [FromRoute] Guid deviceId,
        CancellationToken cancellationToken)
    {
        var actorUserId = ResolveCurrentUserId();
        if (!actorUserId.HasValue)
        {
            return Unauthorized();
        }

        try
        {
            await _activateTrustedDeviceUseCase.ExecuteAsync(deviceId, actorUserId.Value, cancellationToken);
            return NoContent();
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

    [HttpPost("{deviceId:guid}/deactivate")]
    [Authorize(Policy = "CenterManagerPolicy")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Deactivate(
        [FromRoute] Guid deviceId,
        [FromBody] TrustedDeviceActionRequest? request,
        CancellationToken cancellationToken)
    {
        var actorUserId = ResolveCurrentUserId();
        if (!actorUserId.HasValue)
        {
            return Unauthorized();
        }

        try
        {
            await _deactivateTrustedDeviceUseCase.ExecuteAsync(deviceId, actorUserId.Value, request?.Reason, cancellationToken);
            return NoContent();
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

    [HttpPost("{deviceId:guid}/revoke")]
    [Authorize(Policy = "CenterManagerPolicy")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Revoke(
        [FromRoute] Guid deviceId,
        [FromBody] TrustedDeviceActionRequest? request,
        CancellationToken cancellationToken)
    {
        var actorUserId = ResolveCurrentUserId();
        if (!actorUserId.HasValue)
        {
            return Unauthorized();
        }

        try
        {
            await _revokeTrustedDeviceUseCase.ExecuteAsync(deviceId, actorUserId.Value, request?.Reason, cancellationToken);
            return NoContent();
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

    [HttpPost("{deviceId:guid}/challenge")]
    [Authorize(Policy = "EmployeePolicy")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> IssueChallenge(
        [FromRoute] Guid deviceId,
        [FromBody] IssueDeviceChallengeRequest? request,
        CancellationToken cancellationToken)
    {
        var userId = ResolveCurrentUserId();
        if (!userId.HasValue)
        {
            return Unauthorized();
        }

        if (_employeeLookupService == null)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "سرویس جستجوی کارمند در دسترس نیست",
                Detail = "Employee lookup service is not configured."
            });
        }

        var details = await _employeeLookupService.GetEmployeeDetailsByUserIdAsync(userId.Value, cancellationToken);
        if (details == null)
        {
            return Forbid();
        }

        request ??= new IssueDeviceChallengeRequest();

        try
        {
            var (challengeId, nonce) = await _issueDeviceChallengeUseCase.ExecuteAsync(
                deviceId,
                userId.Value,
                details.Value.OrganizationId,
                request.Purpose,
                request.TtlSeconds,
                cancellationToken);

            return Ok(new { challengeId, nonce });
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

    /// <summary>
    /// Returns all trusted devices registered for the currently authenticated employee.
    /// Device identity is resolved from the authenticated user; client-supplied user identifiers are not trusted.
    /// </summary>
    [HttpGet("my-devices")]
    [HttpGet("/api/identity/trusted-devices/my-devices")]
    [Authorize(Policy = "EmployeePolicy")]
    [ProducesResponseType(typeof(MyTrustedDevicesResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetMyDevices(CancellationToken cancellationToken)
    {
        if (_getMyTrustedDevicesUseCase == null)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "سرویس در دسترس نیست",
                Detail = "Trusted device service is not configured."
            });
        }

        var userId = ResolveCurrentUserId();
        if (!userId.HasValue)
        {
            return Unauthorized();
        }

        try
        {
            var result = await _getMyTrustedDevicesUseCase.ExecuteAsync(cancellationToken);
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

    // Compatibility aliases matching use-case names.
    public Task<IActionResult> RegisterTrustedDevice(RegisterTrustedDeviceRequest request, CancellationToken cancellationToken)
        => Register(request, cancellationToken);

    public Task<IActionResult> ActivateTrustedDevice(Guid deviceId, CancellationToken cancellationToken)
        => Activate(deviceId, cancellationToken);

    public Task<IActionResult> DeactivateTrustedDevice(Guid deviceId, TrustedDeviceActionRequest? request, CancellationToken cancellationToken)
        => Deactivate(deviceId, request, cancellationToken);

    public Task<IActionResult> RevokeTrustedDevice(Guid deviceId, TrustedDeviceActionRequest? request, CancellationToken cancellationToken)
        => Revoke(deviceId, request, cancellationToken);

    public Task<IActionResult> IssueDeviceChallenge(Guid deviceId, IssueDeviceChallengeRequest? request, CancellationToken cancellationToken)
        => IssueChallenge(deviceId, request, cancellationToken);

    private Guid? ResolveCurrentUserId()
    {
        if (_currentUserService != null && _currentUserService.UserId != Guid.Empty)
        {
            return _currentUserService.UserId;
        }

        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(claim, out var userId) ? userId : null;
    }
}
