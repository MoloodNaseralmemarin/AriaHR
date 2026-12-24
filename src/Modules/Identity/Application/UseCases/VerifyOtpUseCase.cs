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
    private readonly ITrustedDeviceRepository? _identityDeviceRepository;
    private readonly RegisterTrustedDeviceUseCase? _registerTrustedDeviceUseCase;

    public VerifyOtpUseCase(
        IUserRepository userRepository,
        IOtpCodeRepository otpCodeRepository,
        IUserRoleRepository userRoleRepository,
        ITokenService tokenService,
        IOptions<OtpOptions> otpOptions,
        IRefreshTokenRepository? refreshTokenRepository = null,
        IEmployeeLookupService? employeeLookupService = null,
        ITrustedDeviceService? trustedDeviceService = null,
        ITrustedDeviceRepository? identityDeviceRepository = null,
        RegisterTrustedDeviceUseCase? registerTrustedDeviceUseCase = null)
    {
        _userRepository = userRepository;
        _otpCodeRepository = otpCodeRepository;
        _userRoleRepository = userRoleRepository;
        _tokenService = tokenService;
        _otpOptions = otpOptions.Value;
        _refreshTokenRepository = refreshTokenRepository;
        _employeeLookupService = employeeLookupService;
        _trustedDeviceService = trustedDeviceService;
        _identityDeviceRepository = identityDeviceRepository;
        _registerTrustedDeviceUseCase = registerTrustedDeviceUseCase;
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

        var roles = await _userRoleRepository.GetRolesByUserIdAsync(user.Id, cancellationToken);
        var roleNames = roles.Select(r => r.Name).ToList();

        // First login: register the first trusted device in the authoritative Identity store.
        // Registration only happens when no active trusted device exists; an existing device is never
        // silently replaced by logging in from another device. Attendance auto-binding remains a fallback.
        if (!string.IsNullOrWhiteSpace(request.DeviceId) && _employeeLookupService != null)
        {
            var details = await _employeeLookupService.GetEmployeeDetailsByUserIdAsync(user.Id, cancellationToken);
            if (details.HasValue)
            {
                var employeeId = details.Value.EmployeeId;
                var organizationId = details.Value.OrganizationId;

                bool hasActiveDevice = false;
                if (_identityDeviceRepository != null)
                {
                    var existing = await _identityDeviceRepository.GetActiveByEmployeeAsync(organizationId, employeeId, cancellationToken);
                    hasActiveDevice = existing != null;
                }
                else if (_trustedDeviceService != null)
                {
                    var existing = await _trustedDeviceService.GetActiveDeviceAsync(employeeId, cancellationToken);
                    hasActiveDevice = existing != null;
                }

                if (!hasActiveDevice)
                {
                    string platformValue = string.IsNullOrWhiteSpace(request.Platform) ? "unknown" : request.Platform.Trim();
                    string? deviceNameValue = string.IsNullOrWhiteSpace(request.DeviceName)
                        ? (string.IsNullOrWhiteSpace(request.DeviceInfo) ? null : request.DeviceInfo.Trim())
                        : request.DeviceName.Trim();

                    if (_identityDeviceRepository != null && _registerTrustedDeviceUseCase != null &&
                        !string.IsNullOrWhiteSpace(request.PublicKey) && !string.IsNullOrWhiteSpace(request.KeyAlgorithm))
                    {
                        await _registerTrustedDeviceUseCase.ExecuteAsync(
                            user.Id,
                            employeeId,
                            organizationId,
                            request.DeviceId,
                            platformValue,
                            request.PublicKey.Trim(),
                            request.KeyAlgorithm.Trim().ToUpperInvariant(),
                            deviceNameValue,
                            cancellationToken);
                    }
                    else if (_trustedDeviceService != null)
                    {
                        // Older clients send only DeviceId and use the legacy Organization store.
                        // Check that store before registering so a device created on the first login
                        // does not cause every subsequent login to throw "already has an active device".
                        var legacyActiveDevice = await _trustedDeviceService.GetActiveDeviceAsync(employeeId, cancellationToken);
                        if (legacyActiveDevice == null)
                        {
                            await _trustedDeviceService.RegisterDeviceAsync(employeeId, request.DeviceId, cancellationToken);
                        }
                    }
                }
            }
        }

        string accessToken = _tokenService.GenerateAccessToken(user, roleNames);
        var expiresAt = DateTime.UtcNow.AddMinutes(_tokenService.AccessTokenExpirationMinutes);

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

        // Consume the OTP after device registration and refresh-token persistence succeed.
        // A failed device or refresh-token write must not burn the user's verification code.
        otpCode.IsUsed = true;
        await _otpCodeRepository.UpdateAsync(otpCode, cancellationToken);

        user.LastLoginAt = DateTime.UtcNow;
        await _userRepository.UpdateAsync(user, cancellationToken);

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