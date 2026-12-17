using AriaHR.Modules.Identity.Application.Common;
using AriaHR.Modules.Identity.Application.DTOs;
using AriaHR.Modules.Identity.Application.Options;
using AriaHR.Modules.Identity.Application.Repositories;
using AriaHR.Modules.Identity.Application.Services;
using AriaHR.Modules.Identity.Domain.Entities;
using AriaHR.Shared.Services;
using Microsoft.Extensions.Options;

namespace AriaHR.Modules.Identity.Application.UseCases;

public record VerifyOtpResult(
    bool Success,
    string? ErrorMessage = null,
    VerifyOtpResponse? Response = null,
    string? ErrorType = null);

public class VerifyOtpUseCase
{
    private readonly IUserRepository _userRepository;
    private readonly IOtpCodeRepository _otpCodeRepository;
    private readonly IUserRoleRepository _userRoleRepository;
    private readonly ITokenService _tokenService;
    private readonly OtpOptions _otpOptions;
    private readonly IRefreshTokenRepository? _refreshTokenRepository;
    private readonly IEmployeeLookupService? _employeeLookupService;
    private readonly ITrustedDeviceService? _trustedDeviceService;

    public VerifyOtpUseCase(
        IUserRepository userRepository,
        IOtpCodeRepository otpCodeRepository,
        IUserRoleRepository userRoleRepository,
        ITokenService tokenService,
        IOptions<OtpOptions> otpOptions,
        IRefreshTokenRepository? refreshTokenRepository = null,
        IEmployeeLookupService? employeeLookupService = null,
        ITrustedDeviceService? trustedDeviceService = null)
    {
        _userRepository = userRepository;
        _otpCodeRepository = otpCodeRepository;
        _userRoleRepository = userRoleRepository;
        _tokenService = tokenService;
        _otpOptions = otpOptions.Value;
        _refreshTokenRepository = refreshTokenRepository;
        _employeeLookupService = employeeLookupService;
        _trustedDeviceService = trustedDeviceService;
    }

    public async Task<VerifyOtpResult> ExecuteAsync(VerifyOtpRequest request, CancellationToken cancellationToken = default, string? clientIp = null)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.PhoneNumber) || string.IsNullOrWhiteSpace(request.Code))
        {
            return new VerifyOtpResult(false, "شماره تلفن و کد تایید الزامی است.");
        }

        string normalizedPhone = MobileNumberNormalizer.Normalize(request.PhoneNumber);
        if (string.IsNullOrWhiteSpace(normalizedPhone))
        {
            return new VerifyOtpResult(false, "فرمت شماره تلفن نامعتبر است.");
        }

        var user = await _userRepository.GetByPhoneNumberAsync(normalizedPhone, cancellationToken);
        if (user == null || !user.IsActive)
        {
            return new VerifyOtpResult(false, "کاربری با این شماره تلفن یافت نشد یا حساب غیرفعال است.");
        }

        var otpCode = await _otpCodeRepository.GetLatestActiveCodeAsync(user.Id, normalizedPhone, cancellationToken);
        if (otpCode == null || otpCode.IsUsed)
        {
            return new VerifyOtpResult(false, "کد تایید نامعتبر یا استفاده شده است.", ErrorType: "INVALID_CODE");
        }

        if (otpCode.ExpiresAtUtc < DateTime.UtcNow)
        {
            return new VerifyOtpResult(false, "کد تایید منقضی شده است.", ErrorType: "EXPIRED_CODE");
        }

        if (otpCode.AttemptCount >= _otpOptions.MaxAttempts)
        {
            return new VerifyOtpResult(false, "تعداد تلاش‌های ناموفق بیش از حد مجاز است.", ErrorType: "MAX_ATTEMPTS_EXCEEDED");
        }

        string submittedHash = _tokenService.HashToken(request.Code);
        if (!string.Equals(submittedHash, otpCode.CodeHash, StringComparison.OrdinalIgnoreCase))
        {
            otpCode.AttemptCount++;
            await _otpCodeRepository.UpdateAsync(otpCode, cancellationToken);
            return new VerifyOtpResult(false, "کد تایید اشتباه است.", ErrorType: "INVALID_CODE");
        }

        otpCode.IsUsed = true;
        await _otpCodeRepository.UpdateAsync(otpCode, cancellationToken);

        user.LastLoginAt = DateTime.UtcNow;
        await _userRepository.UpdateAsync(user, cancellationToken);

        var roles = await _userRoleRepository.GetRolesByUserIdAsync(user.Id, cancellationToken);
        var roleNames = roles.Select(r => r.Name).ToList();

        // First login: automatically register the device used for login.
        // Registration only happens when no active trusted device exists; an existing device is never
        // silently replaced by logging in from another device.
        if (!string.IsNullOrWhiteSpace(request.DeviceId) && _trustedDeviceService != null)
        {
            try
            {
                Guid? employeeId = null;
                if (_employeeLookupService != null)
                {
                    var details = await _employeeLookupService.GetEmployeeDetailsByUserIdAsync(user.Id, cancellationToken);
                    if (details.HasValue)
                    {
                        employeeId = details.Value.EmployeeId;
                    }
                }

                if (employeeId.HasValue)
                {
                    try
                    {
                        await _trustedDeviceService.RegisterDeviceAsync(employeeId.Value, request.DeviceId, cancellationToken);
                    }
                    catch (InvalidOperationException)
                    {
                        // Already has an active trusted device; do not replace.
                    }
                }
            }
            catch
            {
                // Do not block login on device registration failure.
            }
        }

        string accessToken = _tokenService.GenerateAccessToken(user, roleNames);
        var expiresAt = DateTime.UtcNow.AddMinutes(_tokenService.AccessTokenExpirationMinutes);

        // Issue a refresh token for the new session so the client can renew the
        // access token without forcing the user to log in again.
        string? refreshToken = null;
        DateTime? refreshTokenExpiresAt = null;
        if (_refreshTokenRepository != null)
        {
            refreshToken = _tokenService.GenerateRefreshToken();
            string refreshTokenHash = _tokenService.HashToken(refreshToken);
            var refreshExpires = DateTime.UtcNow.AddMinutes(_tokenService.AccessTokenExpirationMinutes);

            await _refreshTokenRepository.AddAsync(new AriaHR.Modules.Identity.Domain.Entities.RefreshToken
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                TokenHash = refreshTokenHash,
                ExpiresAtUtc = refreshExpires,
                IsRevoked = false,
                CreatedByIp = clientIp,
                CreatedAtUtc = DateTime.UtcNow
            }, cancellationToken);

            refreshTokenExpiresAt = refreshExpires;
        }

        var userDto = new UserResponse(
            user.Id,
            user.FirstName,
            user.LastName,
            user.PhoneNumber,
            roleNames,
            user.OrganizationId);

        var response = new VerifyOtpResponse(accessToken, expiresAt, userDto, refreshToken, refreshTokenExpiresAt);

        return new VerifyOtpResult(true, Response: response);
    }
}
