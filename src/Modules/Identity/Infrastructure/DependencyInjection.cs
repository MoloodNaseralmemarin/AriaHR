using System.Data.Common;
using AriaHR.Modules.Identity.Application.Options;
using AriaHR.Modules.Identity.Application.Repositories;
using AriaHR.Modules.Identity.Application.Services;
using AriaHR.Modules.Identity.Application.UseCases;
using AriaHR.Modules.Identity.Application.UseCases.RefreshToken;
using AriaHR.Modules.Identity.Infrastructure.Authentication;
using AriaHR.Modules.Identity.Infrastructure.Persistence;
using AriaHR.Modules.Identity.Infrastructure.Repositories;
using AriaHR.Modules.Identity.Infrastructure.Services;
using AriaHR.Shared.Services;
using AriaHR.Shared.Contracts.Reporting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AriaHR.Modules.Identity.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddIdentityModule(
        this IServiceCollection services,
        IConfiguration configuration,
        string? connectionString = null)
    {
        return services.AddIdentityInfrastructure(configuration, connectionString);
    }

    public static IServiceCollection AddIdentityInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        string? connectionString = null)
    {
        connectionString ??= configuration.GetConnectionString("DefaultConnection");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Database connection string 'DefaultConnection' is not configured.");
        }

        // Shared with AttendanceDbContext so device binding and the first attendance write can run
        // in a single transaction.
        services.TryAddScoped<DbConnection>(_ => new SqlConnection(connectionString));

        services.AddDbContext<IdentityDbContext>((serviceProvider, options) =>
        {
            options.UseSqlServer(serviceProvider.GetRequiredService<DbConnection>(), sqlOptions =>
            {
                sqlOptions.MigrationsHistoryTable("__EFMigrationsHistory_Identity");
            });
        });

        // Options
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<OtpOptions>(configuration.GetSection(OtpOptions.SectionName));

        // Repositories
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IRoleRepository, RoleRepository>();
        services.AddScoped<IUserRoleRepository, UserRoleRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<IOtpCodeRepository, OtpCodeRepository>();
        services.AddScoped<ITrustedDeviceRepository, TrustedDeviceRepository>();
        services.AddScoped<ITrustedDeviceHistoryRepository, TrustedDeviceHistoryRepository>();
        services.AddScoped<IDeviceChallengeRepository, DeviceChallengeRepository>();

        // Services
        services.AddScoped<ITokenService, JwtTokenService>();
        services.AddScoped<IAuthNotificationService, AuthNotificationService>();
        services.AddScoped<IDeviceSignatureVerifier, DeviceSignatureVerifier>();
        services.AddScoped<ITrustedDeviceLookupService, TrustedDeviceLookupService>();
        services.AddScoped<ITrustedDeviceStatusService, TrustedDeviceStatusService>();
        services.AddScoped<IIdentityUserReportingReadService, IdentityUserReportingReadService>();

        // Use Cases
        services.AddScoped<SendOtpUseCase>();
        services.AddScoped<VerifyOtpUseCase>();
        services.AddScoped<GetCurrentUserUseCase>();
        services.AddScoped<LogoutUseCase>();
        services.AddScoped<RefreshTokenUseCase>();
        services.AddScoped<IGetCenterManagersUseCase, GetCenterManagersUseCase>();
        services.AddScoped<RegisterTrustedDeviceUseCase>();
        services.AddScoped<ActivateTrustedDeviceUseCase>();
        services.AddScoped<IssueDeviceChallengeUseCase>();
        services.AddScoped<DeactivateTrustedDeviceUseCase>();
        services.AddScoped<RevokeTrustedDeviceUseCase>();
        services.AddScoped<IGetMyTrustedDevicesUseCase, GetMyTrustedDevicesUseCase>();

        return services;
    }
}
