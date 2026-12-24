using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using AriaHR.Modules.Identity.Application.DTOs;
using AriaHR.Modules.Identity.Application.Options;
using AriaHR.Modules.Identity.Application.Services;
using AriaHR.Modules.Identity.Application.UseCases;
using AriaHR.Modules.Identity.Domain.Entities;
using AriaHR.Modules.Identity.Infrastructure.Authentication;
using AriaHR.Modules.Identity.Infrastructure.Persistence;
using AriaHR.Modules.Identity.Infrastructure.Repositories;
using AriaHR.Modules.Identity.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace AriaHR.Modules.Identity.Tests;

public class IdentityAuthenticationTests
{
    private readonly DbContextOptions<IdentityDbContext> _dbContextOptions;
    private readonly IOptions<JwtOptions> _jwtOptions;
    private readonly IOptions<OtpOptions> _otpOptions;

    public IdentityAuthenticationTests()
    {
        _dbContextOptions = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _jwtOptions = Options.Create(new JwtOptions
        {
            Issuer = "AriaHR.TestIssuer",
            Audience = "AriaHR.TestAudience",
            SecretKey = "SUPER_SECRET_KEY_FOR_UNIT_TESTING_PURPOSES_ONLY_MIN_256_BITS",
            AccessTokenExpirationMinutes = 60,
            RefreshTokenExpirationDays = 7
        });

        _otpOptions = Options.Create(new OtpOptions
        {
            CodeLength = 4,
            ExpirationMinutes = 2,
            MaxAttempts = 5
        });
    }

    private IdentityDbContext CreateDbContext() => new(_dbContextOptions);

    [Fact]
    public async Task SendOtp_ExistingUser_CreatesHashedOtpCode()
    {
        // Arrange
        using var dbContext = CreateDbContext();
        var userRepo = new UserRepository(dbContext);
        var otpRepo = new OtpCodeRepository(dbContext);
        var tokenService = new JwtTokenService(_jwtOptions);
        var notificationService = new AuthNotificationService(NullLogger<AuthNotificationService>.Instance);

        var testUser = new User
        {
            Id = Guid.NewGuid(),
            FirstName = "Ali",
            LastName = "Ahmadi",
            PhoneNumber = "09121112233",
            Email = "ali@ariahr.com",
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };
        await dbContext.Users.AddAsync(testUser);
        await dbContext.SaveChangesAsync();

        var sendOtpUseCase = new SendOtpUseCase(userRepo, otpRepo, notificationService, tokenService, _otpOptions);

        // Act
        var result = await sendOtpUseCase.ExecuteAsync(new SendOtpRequest("09121112233"));

        // Assert
        Assert.True(result.Success);
        Assert.NotNull(result.OtpCode);
        Assert.Equal(4, result.OtpCode.Length);

        var createdOtp = await dbContext.OtpCodes.FirstOrDefaultAsync(o => o.UserId == testUser.Id);
        Assert.NotNull(createdOtp);
        Assert.Equal("09121112233", createdOtp.PhoneNumber);
        Assert.False(createdOtp.IsUsed);
        Assert.True(createdOtp.ExpiresAtUtc > DateTime.UtcNow);

        // Raw code must not match database stored hash directly
        Assert.NotEqual(result.OtpCode, createdOtp.CodeHash);
        // Hashing raw code must match database stored hash
        Assert.Equal(tokenService.HashToken(result.OtpCode), createdOtp.CodeHash);
    }

    private class TestAuthNotificationService : IAuthNotificationService
    {
        public int SendOtpCalls { get; private set; }
        public string? LastPhoneNumber { get; private set; }
        public string? LastCode { get; private set; }

        public Task SendOtpAsync(string phoneNumber, string code, CancellationToken cancellationToken = default)
        {
            SendOtpCalls++;
            LastPhoneNumber = phoneNumber;
            LastCode = code;
            return Task.CompletedTask;
        }

        public Task SendPasswordResetCodeAsync(string phoneNumber, string code, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SendRegistrationOtpAsync(string mobileNumber, string code, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    [Fact]
    public async Task SendOtp_WhenUseStaticCodeIsTrue_Generates1234_AndBypassesSms()
    {
        // Arrange
        using var dbContext = CreateDbContext();
        var userRepo = new UserRepository(dbContext);
        var otpRepo = new OtpCodeRepository(dbContext);
        var userRoleRepo = new UserRoleRepository(dbContext);
        var tokenService = new JwtTokenService(_jwtOptions);
        var notificationMock = new TestAuthNotificationService();

        var testUser = new User
        {
            Id = Guid.NewGuid(),
            FirstName = "Ali",
            LastName = "Ahmadi",
            PhoneNumber = "09121112233",
            Email = "ali@ariahr.com",
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };
        var role = new Role { Id = Guid.NewGuid(), Name = "Employee", Description = "Employee" };
        var userRole = new UserRole { UserId = testUser.Id, RoleId = role.Id };

        await dbContext.Users.AddAsync(testUser);
        await dbContext.Roles.AddAsync(role);
        await dbContext.UserRoles.AddAsync(userRole);
        await dbContext.SaveChangesAsync();

        var staticOtpOptions = Options.Create(new OtpOptions
        {
            UseStaticCode = true,
            StaticCode = "1234",
            CodeLength = 4,
            ExpirationMinutes = 2,
            MaxAttempts = 5
        });

        var sendOtpUseCase = new SendOtpUseCase(userRepo, otpRepo, notificationMock, tokenService, staticOtpOptions);
        var verifyOtpUseCase = new VerifyOtpUseCase(userRepo, otpRepo, userRoleRepo, tokenService, staticOtpOptions);

        // Act - Request OTP
        var sendResult = await sendOtpUseCase.ExecuteAsync(new SendOtpRequest("09121112233"));

        // Assert - Code is 1234 and no SMS was sent
        Assert.True(sendResult.Success);
        Assert.Equal("1234", sendResult.OtpCode);
        Assert.Equal(0, notificationMock.SendOtpCalls);

        // Verify OTP entity is persisted and hashed in DB
        var persistedOtp = await dbContext.OtpCodes.FirstOrDefaultAsync(o => o.UserId == testUser.Id);
        Assert.NotNull(persistedOtp);
        Assert.False(persistedOtp.IsUsed);
        Assert.Equal(tokenService.HashToken("1234"), persistedOtp.CodeHash);

        // Act - User logs in with 1234
        var verifyResult = await verifyOtpUseCase.ExecuteAsync(new VerifyOtpRequest("09121112233", "1234"));

        // Assert - Login succeeds and token is generated
        Assert.True(verifyResult.Success);
        Assert.NotNull(verifyResult.Response);
        Assert.False(string.IsNullOrWhiteSpace(verifyResult.Response.AccessToken));

        // OTP is marked used in DB, preventing replay
        var usedOtp = await dbContext.OtpCodes.FirstAsync(o => o.Id == persistedOtp.Id);
        Assert.True(usedOtp.IsUsed);

        // Replay attempt fails
        var replayResult = await verifyOtpUseCase.ExecuteAsync(new VerifyOtpRequest("09121112233", "1234"));
        Assert.False(replayResult.Success);
        Assert.Equal("INVALID_CODE", replayResult.ErrorType);
    }

    [Fact]
    public async Task SendOtp_WhenUseStaticCodeIsFalse_GeneratesDynamicCode_AndSendsSms()
    {
        // Arrange
        using var dbContext = CreateDbContext();
        var userRepo = new UserRepository(dbContext);
        var otpRepo = new OtpCodeRepository(dbContext);
        var tokenService = new JwtTokenService(_jwtOptions);
        var notificationMock = new TestAuthNotificationService();

        var testUser = new User
        {
            Id = Guid.NewGuid(),
            FirstName = "Ali",
            LastName = "Ahmadi",
            PhoneNumber = "09121112233",
            Email = "ali@ariahr.com",
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };
        await dbContext.Users.AddAsync(testUser);
        await dbContext.SaveChangesAsync();

        var dynamicOtpOptions = Options.Create(new OtpOptions
        {
            UseStaticCode = false,
            StaticCode = "1234",
            CodeLength = 4,
            ExpirationMinutes = 2,
            MaxAttempts = 5
        });

        var sendOtpUseCase = new SendOtpUseCase(userRepo, otpRepo, notificationMock, tokenService, dynamicOtpOptions);

        // Act
        var result = await sendOtpUseCase.ExecuteAsync(new SendOtpRequest("09121112233"));

        // Assert
        Assert.True(result.Success);
        Assert.NotNull(result.OtpCode);
        Assert.Equal(4, result.OtpCode.Length);
        Assert.Equal(1, notificationMock.SendOtpCalls);
        Assert.Equal("09121112233", notificationMock.LastPhoneNumber);
        Assert.Equal(result.OtpCode, notificationMock.LastCode);
    }

    [Fact]
    public async Task SendOtp_ThenVerifyOtp_WithReturnedCode_Succeeds_AndPreventsReuse()
    {
        // Arrange
        using var dbContext = CreateDbContext();
        var userRepo = new UserRepository(dbContext);
        var otpRepo = new OtpCodeRepository(dbContext);
        var userRoleRepo = new UserRoleRepository(dbContext);
        var tokenService = new JwtTokenService(_jwtOptions);
        var notificationService = new AuthNotificationService(NullLogger<AuthNotificationService>.Instance);

        var testUser = new User
        {
            Id = Guid.NewGuid(),
            FirstName = "SystemAdmin",
            LastName = "User",
            PhoneNumber = "09376421351",
            Email = "admin@ariahr.com",
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };
        var role = new Role { Id = Guid.NewGuid(), Name = "SystemAdmin", Description = "System Admin Role" };
        var userRole = new UserRole { UserId = testUser.Id, RoleId = role.Id };

        await dbContext.Users.AddAsync(testUser);
        await dbContext.Roles.AddAsync(role);
        await dbContext.UserRoles.AddAsync(userRole);
        await dbContext.SaveChangesAsync();

        var sendOtpUseCase = new SendOtpUseCase(userRepo, otpRepo, notificationService, tokenService, _otpOptions);
        var verifyOtpUseCase = new VerifyOtpUseCase(userRepo, otpRepo, userRoleRepo, tokenService, _otpOptions);

        // 1. Send OTP
        var sendResult = await sendOtpUseCase.ExecuteAsync(new SendOtpRequest("09376421351"));
        Assert.True(sendResult.Success);
        Assert.NotNull(sendResult.OtpCode);

        // 2. Verify with exact generated code
        var verifyResult = await verifyOtpUseCase.ExecuteAsync(new VerifyOtpRequest("09376421351", sendResult.OtpCode));
        Assert.True(verifyResult.Success);
        Assert.NotNull(verifyResult.Response);
        Assert.Contains("SystemAdmin", verifyResult.Response.User.Roles);

        // 3. Reusing same code must fail
        var reuseResult = await verifyOtpUseCase.ExecuteAsync(new VerifyOtpRequest("09376421351", sendResult.OtpCode));
        Assert.False(reuseResult.Success);
        Assert.Equal("INVALID_CODE", reuseResult.ErrorType);
    }

    [Fact]
    public async Task SendOtp_UnknownUser_Fails_AndDoesNotCreateAccount()
    {
        // Arrange
        using var dbContext = CreateDbContext();
        var userRepo = new UserRepository(dbContext);
        var otpRepo = new OtpCodeRepository(dbContext);
        var tokenService = new JwtTokenService(_jwtOptions);
        var notificationService = new AuthNotificationService(NullLogger<AuthNotificationService>.Instance);

        var sendOtpUseCase = new SendOtpUseCase(userRepo, otpRepo, notificationService, tokenService, _otpOptions);

        // Act
        var result = await sendOtpUseCase.ExecuteAsync(new SendOtpRequest("09999999999"));

        // Assert
        Assert.False(result.Success);
        Assert.Contains("یافت نشد", result.ErrorMessage);

        var userCount = await dbContext.Users.CountAsync();
        Assert.Equal(0, userCount);
    }

    [Fact]
    public async Task VerifyOtp_CorrectOtp_IssuesJwtWithRoleClaims()
    {
        // Arrange
        using var dbContext = CreateDbContext();
        var userRepo = new UserRepository(dbContext);
        var otpRepo = new OtpCodeRepository(dbContext);
        var userRoleRepo = new UserRoleRepository(dbContext);
        var tokenService = new JwtTokenService(_jwtOptions);

        var testUser = new User
        {
            Id = Guid.NewGuid(),
            FirstName = "Sara",
            LastName = "Rezai",
            PhoneNumber = "09123334455",
            Email = "sara@ariahr.com",
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };
        var role = new Role { Id = Guid.NewGuid(), Name = "SystemAdmin", Description = "Admin" };
        var userRole = new UserRole { UserId = testUser.Id, RoleId = role.Id };

        await dbContext.Users.AddAsync(testUser);
        await dbContext.Roles.AddAsync(role);
        await dbContext.UserRoles.AddAsync(userRole);

        string code = "4321";
        var otpCode = new OtpCode
        {
            Id = Guid.NewGuid(),
            UserId = testUser.Id,
            PhoneNumber = "09123334455",
            CodeHash = tokenService.HashToken(code),
            CreatedAtUtc = DateTime.UtcNow,
            ExpiresAtUtc = DateTime.UtcNow.AddMinutes(2),
            IsUsed = false,
            AttemptCount = 0
        };
        await dbContext.OtpCodes.AddAsync(otpCode);
        await dbContext.SaveChangesAsync();

        var verifyOtpUseCase = new VerifyOtpUseCase(userRepo, otpRepo, userRoleRepo, tokenService, _otpOptions);

        // Act
        var result = await verifyOtpUseCase.ExecuteAsync(new VerifyOtpRequest("09123334455", code));

        // Assert
        Assert.True(result.Success);
        Assert.NotNull(result.Response);
        Assert.False(string.IsNullOrWhiteSpace(result.Response.AccessToken));
        Assert.Contains("SystemAdmin", result.Response.User.Roles);

        var handler = new JwtSecurityTokenHandler();
        var jwtToken = handler.ReadJwtToken(result.Response.AccessToken);
        Assert.Contains(jwtToken.Claims, c => c.Type == ClaimTypes.Role && c.Value == "SystemAdmin");
        Assert.Contains(jwtToken.Claims, c => c.Type == ClaimTypes.NameIdentifier && c.Value == testUser.Id.ToString());
    }

    [Fact]
    public async Task VerifyOtp_UserWithOrganization_IncludesOrganizationIdAndJwtClaim()
    {
        // Arrange
        using var dbContext = CreateDbContext();
        var userRepo = new UserRepository(dbContext);
        var otpRepo = new OtpCodeRepository(dbContext);
        var userRoleRepo = new UserRoleRepository(dbContext);
        var tokenService = new JwtTokenService(_jwtOptions);

        var expectedOrgId = Guid.NewGuid();
        var testUser = new User
        {
            Id = Guid.NewGuid(),
            FirstName = "Center",
            LastName = "Manager",
            PhoneNumber = "09000000002",
            Email = "manager@ariahr.com",
            OrganizationId = expectedOrgId,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };
        var role = new Role { Id = Guid.NewGuid(), Name = "CenterManager", Description = "Center Manager" };
        var userRole = new UserRole { UserId = testUser.Id, RoleId = role.Id };

        await dbContext.Users.AddAsync(testUser);
        await dbContext.Roles.AddAsync(role);
        await dbContext.UserRoles.AddAsync(userRole);

        string code = "1234";
        var otpCode = new OtpCode
        {
            Id = Guid.NewGuid(),
            UserId = testUser.Id,
            PhoneNumber = "09000000002",
            CodeHash = tokenService.HashToken(code),
            CreatedAtUtc = DateTime.UtcNow,
            ExpiresAtUtc = DateTime.UtcNow.AddMinutes(2),
            IsUsed = false,
            AttemptCount = 0
        };
        await dbContext.OtpCodes.AddAsync(otpCode);
        await dbContext.SaveChangesAsync();

        var verifyOtpUseCase = new VerifyOtpUseCase(userRepo, otpRepo, userRoleRepo, tokenService, _otpOptions);

        // Act
        var result = await verifyOtpUseCase.ExecuteAsync(new VerifyOtpRequest("09000000002", code));

        // Assert
        Assert.True(result.Success);
        Assert.NotNull(result.Response);
        Assert.Equal(expectedOrgId, result.Response.User.OrganizationId);
        Assert.Contains("CenterManager", result.Response.User.Roles);

        var handler = new JwtSecurityTokenHandler();
        var jwtToken = handler.ReadJwtToken(result.Response.AccessToken);
        Assert.Contains(jwtToken.Claims, c => c.Type == ClaimTypes.Role && c.Value == "CenterManager");
        var orgClaim = jwtToken.Claims.FirstOrDefault(c => c.Type == "organization_id");
        Assert.NotNull(orgClaim);
        Assert.Equal(expectedOrgId.ToString(), orgClaim.Value);
    }

    [Fact]
    public async Task VerifyOtp_IncorrectCode_FailsAndIncrementsAttempts()
    {
        // Arrange
        using var dbContext = CreateDbContext();
        var userRepo = new UserRepository(dbContext);
        var otpRepo = new OtpCodeRepository(dbContext);
        var userRoleRepo = new UserRoleRepository(dbContext);
        var tokenService = new JwtTokenService(_jwtOptions);

        var testUser = new User
        {
            Id = Guid.NewGuid(),
            FirstName = "Reza",
            LastName = "Khosravi",
            PhoneNumber = "09124445566",
            Email = "reza@ariahr.com",
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };
        await dbContext.Users.AddAsync(testUser);

        var otpCode = new OtpCode
        {
            Id = Guid.NewGuid(),
            UserId = testUser.Id,
            PhoneNumber = "09124445566",
            CodeHash = tokenService.HashToken("1111"),
            CreatedAtUtc = DateTime.UtcNow,
            ExpiresAtUtc = DateTime.UtcNow.AddMinutes(2),
            IsUsed = false,
            AttemptCount = 0
        };
        await dbContext.OtpCodes.AddAsync(otpCode);
        await dbContext.SaveChangesAsync();

        var verifyOtpUseCase = new VerifyOtpUseCase(userRepo, otpRepo, userRoleRepo, tokenService, _otpOptions);

        // Act
        var result = await verifyOtpUseCase.ExecuteAsync(new VerifyOtpRequest("09124445566", "9999"));

        // Assert
        Assert.False(result.Success);
        Assert.Equal("INVALID_CODE", result.ErrorType);

        var updatedOtp = await dbContext.OtpCodes.FirstAsync(o => o.Id == otpCode.Id);
        Assert.Equal(1, updatedOtp.AttemptCount);
    }

    [Fact]
    public async Task VerifyOtp_ExpiredCode_Fails()
    {
        // Arrange
        using var dbContext = CreateDbContext();
        var userRepo = new UserRepository(dbContext);
        var otpRepo = new OtpCodeRepository(dbContext);
        var userRoleRepo = new UserRoleRepository(dbContext);
        var tokenService = new JwtTokenService(_jwtOptions);

        var testUser = new User
        {
            Id = Guid.NewGuid(),
            FirstName = "Maryam",
            LastName = "Nouri",
            PhoneNumber = "09125556677",
            Email = "maryam@ariahr.com",
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };
        await dbContext.Users.AddAsync(testUser);

        var otpCode = new OtpCode
        {
            Id = Guid.NewGuid(),
            UserId = testUser.Id,
            PhoneNumber = "09125556677",
            CodeHash = tokenService.HashToken("2222"),
            CreatedAtUtc = DateTime.UtcNow.AddMinutes(-10),
            ExpiresAtUtc = DateTime.UtcNow.AddMinutes(-5), // Expired
            IsUsed = false,
            AttemptCount = 0
        };
        await dbContext.OtpCodes.AddAsync(otpCode);
        await dbContext.SaveChangesAsync();

        var verifyOtpUseCase = new VerifyOtpUseCase(userRepo, otpRepo, userRoleRepo, tokenService, _otpOptions);

        // Act
        var result = await verifyOtpUseCase.ExecuteAsync(new VerifyOtpRequest("09125556677", "2222"));

        // Assert
        Assert.False(result.Success);
        Assert.Equal("EXPIRED_CODE", result.ErrorType);
    }

    [Fact]
    public async Task VerifyOtp_AlreadyUsedCode_Fails()
    {
        // Arrange
        using var dbContext = CreateDbContext();
        var userRepo = new UserRepository(dbContext);
        var otpRepo = new OtpCodeRepository(dbContext);
        var userRoleRepo = new UserRoleRepository(dbContext);
        var tokenService = new JwtTokenService(_jwtOptions);

        var testUser = new User
        {
            Id = Guid.NewGuid(),
            FirstName = "Kaveh",
            LastName = "Rad",
            PhoneNumber = "09126667788",
            Email = "kaveh@ariahr.com",
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };
        await dbContext.Users.AddAsync(testUser);

        var otpCode = new OtpCode
        {
            Id = Guid.NewGuid(),
            UserId = testUser.Id,
            PhoneNumber = "09126667788",
            CodeHash = tokenService.HashToken("3333"),
            CreatedAtUtc = DateTime.UtcNow,
            ExpiresAtUtc = DateTime.UtcNow.AddMinutes(2),
            IsUsed = true, // Already used
            AttemptCount = 0
        };
        await dbContext.OtpCodes.AddAsync(otpCode);
        await dbContext.SaveChangesAsync();

        var verifyOtpUseCase = new VerifyOtpUseCase(userRepo, otpRepo, userRoleRepo, tokenService, _otpOptions);

        // Act
        var result = await verifyOtpUseCase.ExecuteAsync(new VerifyOtpRequest("09126667788", "3333"));

        // Assert
        Assert.False(result.Success);
        Assert.Equal("INVALID_CODE", result.ErrorType);
    }

    [Fact]
    public async Task VerifyOtp_MaxAttemptsExceeded_Fails()
    {
        // Arrange
        using var dbContext = CreateDbContext();
        var userRepo = new UserRepository(dbContext);
        var otpRepo = new OtpCodeRepository(dbContext);
        var userRoleRepo = new UserRoleRepository(dbContext);
        var tokenService = new JwtTokenService(_jwtOptions);

        var testUser = new User
        {
            Id = Guid.NewGuid(),
            FirstName = "Nima",
            LastName = "Aria",
            PhoneNumber = "09127778899",
            Email = "nima@ariahr.com",
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };
        await dbContext.Users.AddAsync(testUser);

        var otpCode = new OtpCode
        {
            Id = Guid.NewGuid(),
            UserId = testUser.Id,
            PhoneNumber = "09127778899",
            CodeHash = tokenService.HashToken("4444"),
            CreatedAtUtc = DateTime.UtcNow,
            ExpiresAtUtc = DateTime.UtcNow.AddMinutes(2),
            IsUsed = false,
            AttemptCount = 5 // Max attempts reached
        };
        await dbContext.OtpCodes.AddAsync(otpCode);
        await dbContext.SaveChangesAsync();

        var verifyOtpUseCase = new VerifyOtpUseCase(userRepo, otpRepo, userRoleRepo, tokenService, _otpOptions);

        // Act
        var result = await verifyOtpUseCase.ExecuteAsync(new VerifyOtpRequest("09127778899", "4444"));

        // Assert
        Assert.False(result.Success);
        Assert.Equal("MAX_ATTEMPTS_EXCEEDED", result.ErrorType);
    }

    [Fact]
    public async Task SendOtp_ThenVerifyOtp_UserWithoutEmail_Succeeds_AndJwtOmitsEmailClaim()
    {
        // Arrange
        using var dbContext = CreateDbContext();
        var userRepo = new UserRepository(dbContext);
        var otpRepo = new OtpCodeRepository(dbContext);
        var userRoleRepo = new UserRoleRepository(dbContext);
        var tokenService = new JwtTokenService(_jwtOptions);
        var notificationService = new AuthNotificationService(NullLogger<AuthNotificationService>.Instance);

        var testUser = new User
        {
            Id = Guid.NewGuid(),
            FirstName = "NoEmail",
            LastName = "User",
            PhoneNumber = "09128889900",
            Email = null,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };
        var role = new Role { Id = Guid.NewGuid(), Name = "Employee", Description = "Employee" };
        var userRole = new UserRole { UserId = testUser.Id, RoleId = role.Id };

        await dbContext.Users.AddAsync(testUser);
        await dbContext.Roles.AddAsync(role);
        await dbContext.UserRoles.AddAsync(userRole);
        await dbContext.SaveChangesAsync();

        var sendOtpUseCase = new SendOtpUseCase(userRepo, otpRepo, notificationService, tokenService, _otpOptions);
        var verifyOtpUseCase = new VerifyOtpUseCase(userRepo, otpRepo, userRoleRepo, tokenService, _otpOptions);

        // Act
        var sendResult = await sendOtpUseCase.ExecuteAsync(new SendOtpRequest("09128889900"));
        Assert.True(sendResult.Success);
        Assert.NotNull(sendResult.OtpCode);

        var verifyResult = await verifyOtpUseCase.ExecuteAsync(new VerifyOtpRequest("09128889900", sendResult.OtpCode));

        // Assert
        Assert.True(verifyResult.Success);
        Assert.NotNull(verifyResult.Response);
        Assert.Equal("09128889900", verifyResult.Response.User.PhoneNumber);
        Assert.Contains("Employee", verifyResult.Response.User.Roles);

        var jwtToken = new JwtSecurityTokenHandler().ReadJwtToken(verifyResult.Response.AccessToken);
        Assert.DoesNotContain(jwtToken.Claims, c => c.Type == ClaimTypes.Email);
    }

    [Fact]
    public async Task LogoutUseCase_RevokesAllActiveTokensForUser()
    {
        // Arrange
        using var dbContext = CreateDbContext();
        var refreshTokenRepo = new RefreshTokenRepository(dbContext);
        var logoutUseCase = new LogoutUseCase(refreshTokenRepo);

        var userId = Guid.NewGuid();
        var activeToken1 = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TokenHash = "hash1",
            ExpiresAtUtc = DateTime.UtcNow.AddDays(1),
            IsRevoked = false
        };
        var activeToken2 = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TokenHash = "hash2",
            ExpiresAtUtc = DateTime.UtcNow.AddDays(2),
            IsRevoked = false
        };
        var otherUserToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            TokenHash = "hash3",
            ExpiresAtUtc = DateTime.UtcNow.AddDays(1),
            IsRevoked = false
        };

        await dbContext.RefreshTokens.AddRangeAsync(activeToken1, activeToken2, otherUserToken);
        await dbContext.SaveChangesAsync();

        // Act
        await logoutUseCase.ExecuteAsync(userId, CancellationToken.None);

        // Assert
        var token1 = await dbContext.RefreshTokens.FirstAsync(t => t.Id == activeToken1.Id);
        var token2 = await dbContext.RefreshTokens.FirstAsync(t => t.Id == activeToken2.Id);
        var token3 = await dbContext.RefreshTokens.FirstAsync(t => t.Id == otherUserToken.Id);

        Assert.NotNull(token1.RevokedAtUtc);
        Assert.NotNull(token2.RevokedAtUtc);
        Assert.Null(token3.RevokedAtUtc);
    }

    [Fact]
    public async Task VerifyOtp_ExistingLegacyDevice_DoesNotRegisterItAgain_AndLoginSucceeds()
    {
        using var dbContext = CreateDbContext();
        var userRepo = new UserRepository(dbContext);
        var otpRepo = new OtpCodeRepository(dbContext);
        var userRoleRepo = new UserRoleRepository(dbContext);
        var tokenService = new JwtTokenService(_jwtOptions);

        var user = new User
        {
            Id = Guid.NewGuid(),
            FirstName = "Employee",
            LastName = "LegacyDevice",
            PhoneNumber = "09120001122",
            Email = "legacy-device@ariahr.test",
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };
        var role = new Role { Id = Guid.NewGuid(), Name = "Employee", Description = "Employee" };
        await dbContext.Users.AddAsync(user);
        await dbContext.Roles.AddAsync(role);
        await dbContext.UserRoles.AddAsync(new UserRole { UserId = user.Id, RoleId = role.Id });

        const string rawCode = "2468";
        await dbContext.OtpCodes.AddAsync(new OtpCode
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            PhoneNumber = user.PhoneNumber,
            CodeHash = tokenService.HashToken(rawCode),
            CreatedAtUtc = DateTime.UtcNow,
            ExpiresAtUtc = DateTime.UtcNow.AddMinutes(2),
            IsUsed = false,
            AttemptCount = 0
        });
        await dbContext.SaveChangesAsync();

        var employeeId = Guid.NewGuid();
        var organizationId = Guid.NewGuid();
        var legacyDeviceService = new ExistingLegacyDeviceService(employeeId);
        var employeeLookup = new FixedEmployeeLookupService(employeeId, organizationId);
        var identityDeviceRepository = new TrustedDeviceRepository(dbContext);

        var verifyUseCase = new VerifyOtpUseCase(
            userRepo,
            otpRepo,
            userRoleRepo,
            tokenService,
            _otpOptions,
            employeeLookupService: employeeLookup,
            trustedDeviceService: legacyDeviceService,
            identityDeviceRepository: identityDeviceRepository);

        var result = await verifyUseCase.ExecuteAsync(
            new VerifyOtpRequest(user.PhoneNumber, rawCode, DeviceId: "legacy-browser-device"));

        Assert.True(result.Success);
        Assert.NotNull(result.Response);
        Assert.False(string.IsNullOrWhiteSpace(result.Response.AccessToken));
        Assert.Equal(0, legacyDeviceService.RegisterCalls);
    }

    private sealed class FixedEmployeeLookupService(Guid employeeId, Guid organizationId)
        : AriaHR.Shared.Services.IEmployeeLookupService
    {
        public Task<(Guid EmployeeId, Guid OrganizationId)?> GetEmployeeDetailsByUserIdAsync(
            Guid userId,
            CancellationToken cancellationToken = default)
            => Task.FromResult<(Guid EmployeeId, Guid OrganizationId)?>((employeeId, organizationId));

        public Task<IReadOnlyDictionary<Guid, (string FirstName, string LastName, string FullName)>> GetEmployeeNamesByIdsAsync(
            IEnumerable<Guid> employeeIds,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyDictionary<Guid, (string FirstName, string LastName, string FullName)>>(
                new Dictionary<Guid, (string FirstName, string LastName, string FullName)>());
    }

    private sealed class ExistingLegacyDeviceService(Guid employeeId)
        : AriaHR.Shared.Services.ITrustedDeviceService
    {
        public int RegisterCalls { get; private set; }

        public Task<AriaHR.Shared.Services.TrustedDevice?> GetActiveDeviceAsync(
            Guid requestedEmployeeId,
            CancellationToken cancellationToken = default)
            => Task.FromResult<AriaHR.Shared.Services.TrustedDevice?>(
                requestedEmployeeId == employeeId
                    ? new AriaHR.Shared.Services.TrustedDevice
                    {
                        Id = Guid.NewGuid(),
                        EmployeeId = employeeId,
                        DeviceId = "already-registered-device",
                        RegisteredAtUtc = DateTime.UtcNow
                    }
                    : null);

        public Task<AriaHR.Shared.Services.TrustedDevice> RegisterDeviceAsync(
            Guid requestedEmployeeId,
            string deviceId,
            CancellationToken cancellationToken = default)
        {
            RegisterCalls++;
            throw new InvalidOperationException("The legacy device is already registered.");
        }

        public Task<AriaHR.Shared.Services.TrustedDevice> RevokeDeviceAsync(
            Guid requestedEmployeeId,
            CancellationToken cancellationToken = default)
            => throw new NotImplementedException();

        public Task<AriaHR.Shared.Services.TrustedDevice> ReplaceDeviceAsync(
            Guid requestedEmployeeId,
            string newDeviceId,
            CancellationToken cancellationToken = default)
            => throw new NotImplementedException();

        public Task<bool> ValidateDeviceAsync(
            Guid requestedEmployeeId,
            string deviceId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(false);
    }
}
