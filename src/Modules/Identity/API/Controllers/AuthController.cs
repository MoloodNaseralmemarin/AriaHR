using System.Security.Claims;
using AriaHR.Modules.Identity.Application.DTOs;
using AriaHR.Modules.Identity.Application.UseCases;
using AriaHR.Modules.Identity.Application.UseCases.RefreshToken;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;

namespace AriaHR.Modules.Identity.API.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly SendOtpUseCase _sendOtpUseCase;
    private readonly VerifyOtpUseCase _verifyOtpUseCase;
    private readonly GetCurrentUserUseCase _getCurrentUserUseCase;
    private readonly LogoutUseCase _logoutUseCase;
    private readonly RefreshTokenUseCase? _refreshTokenUseCase;
    private readonly IHostEnvironment _env;

    // Backward-compatible constructor used by older callers and tests.
    public AuthController(
        SendOtpUseCase sendOtpUseCase,
        VerifyOtpUseCase verifyOtpUseCase,
        GetCurrentUserUseCase getCurrentUserUseCase,
        LogoutUseCase logoutUseCase,
        IHostEnvironment env)
        : this(sendOtpUseCase, verifyOtpUseCase, getCurrentUserUseCase, logoutUseCase, env, null)
    {
    }

    // Constructor used when a refresh-token use case is available.
    public AuthController(
        SendOtpUseCase sendOtpUseCase,
        VerifyOtpUseCase verifyOtpUseCase,
        GetCurrentUserUseCase getCurrentUserUseCase,
        LogoutUseCase logoutUseCase,
        IHostEnvironment env,
        RefreshTokenUseCase? refreshTokenUseCase)
    {
        _sendOtpUseCase = sendOtpUseCase;
        _verifyOtpUseCase = verifyOtpUseCase;
        _getCurrentUserUseCase = getCurrentUserUseCase;
        _logoutUseCase = logoutUseCase;
        _env = env;
        _refreshTokenUseCase = refreshTokenUseCase;
    }

    // Alternative ordering: refresh use case before the host environment.
    public AuthController(
        SendOtpUseCase sendOtpUseCase,
        VerifyOtpUseCase verifyOtpUseCase,
        GetCurrentUserUseCase getCurrentUserUseCase,
        LogoutUseCase logoutUseCase,
        RefreshTokenUseCase refreshTokenUseCase,
        IHostEnvironment env)
        : this(sendOtpUseCase, verifyOtpUseCase, getCurrentUserUseCase, logoutUseCase, env, refreshTokenUseCase)
    {
    }

    [HttpPost("send-otp")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SendOtp([FromBody] SendOtpRequest request, CancellationToken cancellationToken)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.PhoneNumber))
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "ورودی نامعتبر",
                Detail = "شماره تلفن الزامی است."
            });
        }

        var result = await _sendOtpUseCase.ExecuteAsync(request, cancellationToken);
        if (!result.Success)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "خطا در ارسال کد تایید",
                Detail = result.ErrorMessage
            });
        }

        if (_env.IsDevelopment())
        {
            return Ok(new
            {
                message = "کد تایید با موفقیت ارسال شد",
                otpCode = result.OtpCode
            });
        }

        return Ok(new { message = "کد تایید با موفقیت ارسال شد" });
    }

    [HttpPost("verify-otp")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(VerifyOtpResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> VerifyOtp([FromBody] VerifyOtpRequest request, CancellationToken cancellationToken)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.PhoneNumber) || string.IsNullOrWhiteSpace(request.Code))
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "ورودی نامعتبر",
                Detail = "شماره تلفن و کد تایید الزامی است."
            });
        }

        var result = await _verifyOtpUseCase.ExecuteAsync(request, cancellationToken);
        if (!result.Success)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "اعتبارسنجی ناموفق",
                Detail = result.ErrorMessage
            });
        }

        return Ok(result.Response);
    }

    [HttpPost("refresh")]
    [HttpPost("refresh-token")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthenticationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RefreshToken(
        [FromBody] RefreshTokenRequest request,
        CancellationToken cancellationToken)
    {
        if (_refreshTokenUseCase == null)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new ProblemDetails
            {
                Status = StatusCodes.Status503ServiceUnavailable,
                Title = "سرویس تازه‌سازی توکن در دسترس نیست",
                Detail = "Refresh token service is not configured."
            });
        }

        var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _refreshTokenUseCase.ExecuteAsync(request, clientIp, cancellationToken);

        if (result == null)
        {
            return Unauthorized(new { Message = "Invalid or expired refresh token." });
        }

        return Ok(result);
    }

    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(CurrentUserResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetCurrentUser(CancellationToken cancellationToken)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out var userId))
        {
            return Unauthorized();
        }

        var currentUser = await _getCurrentUserUseCase.ExecuteAsync(userId, cancellationToken);
        if (currentUser == null)
        {
            return Unauthorized();
        }

        return Ok(currentUser);
    }

    [HttpPost("logout")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier)
                       ?? User.FindFirstValue("sub");

        if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out var userId))
        {
            return Unauthorized();
        }

        await _logoutUseCase.ExecuteAsync(userId, cancellationToken);

        return NoContent();
    }
}
