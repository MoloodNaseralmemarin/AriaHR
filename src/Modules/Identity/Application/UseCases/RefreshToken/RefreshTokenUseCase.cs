using AriaHR.Modules.Identity.Application.DTOs;
using AriaHR.Modules.Identity.Application.Repositories;
using AriaHR.Modules.Identity.Application.Services;
using AriaHR.Modules.Identity.Domain.Entities;

namespace AriaHR.Modules.Identity.Application.UseCases.RefreshToken;

public class RefreshTokenUseCase
{
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IUserRepository _userRepository;
    private readonly IUserRoleRepository _userRoleRepository;
    private readonly ITokenService _tokenService;

    public RefreshTokenUseCase(
        IRefreshTokenRepository refreshTokenRepository,
        IUserRepository userRepository,
        IUserRoleRepository userRoleRepository,
        ITokenService tokenService)
    {
        _refreshTokenRepository = refreshTokenRepository ?? throw new ArgumentNullException(nameof(refreshTokenRepository));
        _userRepository = userRepository ?? throw new ArgumentNullException(nameof(userRepository));
        _userRoleRepository = userRoleRepository ?? throw new ArgumentNullException(nameof(userRoleRepository));
        _tokenService = tokenService ?? throw new ArgumentNullException(nameof(tokenService));
    }

    public async Task<AuthenticationResponse?> ExecuteAsync(
        RefreshTokenRequest request,
        string? clientIp = null,
        CancellationToken cancellationToken = default)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            return null;
        }

        string incomingHash = _tokenService.HashToken(request.RefreshToken);
        var storedToken = await _refreshTokenRepository.GetByTokenHashAsync(incomingHash, cancellationToken);

        // A missing, revoked, or expired refresh token cannot renew the session.
        if (storedToken == null || storedToken.IsRevoked || storedToken.ExpiresAtUtc <= DateTime.UtcNow)
        {
            return null;
        }

        var user = await _userRepository.GetByIdAsync(storedToken.UserId, cancellationToken);
        if (user == null || !user.IsActive)
        {
            return null;
        }

        var now = DateTime.UtcNow;

        // Rotate the refresh token so a stolen token cannot be reused, but keep
        // the session's absolute expiry (8 hours from sign-in) unchanged.
        string newPlainRefreshToken = _tokenService.GenerateRefreshToken();
        string newRefreshTokenHash = _tokenService.HashToken(newPlainRefreshToken);

        storedToken.IsRevoked = true;
        storedToken.RevokedAtUtc = now;
        storedToken.ReplacedByTokenHash = newRefreshTokenHash;
        storedToken.UpdatedAtUtc = now;
        await _refreshTokenRepository.UpdateAsync(storedToken, cancellationToken);

        // The session lifetime is defined by the access-token expiration (8 hours).
        // Both the new access token and the rotated refresh token expire together.
        var newAccessExpiration = now.AddMinutes(_tokenService.AccessTokenExpirationMinutes);
        var newRefreshExpiration = storedToken.ExpiresAtUtc < newAccessExpiration
            ? storedToken.ExpiresAtUtc
            : newAccessExpiration;

        var newRefreshTokenEntity = new AriaHR.Modules.Identity.Domain.Entities.RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = newRefreshTokenHash,
            ExpiresAtUtc = newRefreshExpiration,
            IsRevoked = false,
            CreatedByIp = clientIp,
            CreatedAtUtc = now
        };

        await _refreshTokenRepository.AddAsync(newRefreshTokenEntity, cancellationToken);

        var roles = await _userRoleRepository.GetRolesByUserIdAsync(user.Id, cancellationToken);
        var roleNames = roles.Select(r => r.Name).ToList();

        string newAccessToken = _tokenService.GenerateAccessToken(user, roleNames);

        return new AuthenticationResponse(
            newAccessToken,
            newPlainRefreshToken,
            newAccessExpiration,
            newRefreshExpiration);
    }
}