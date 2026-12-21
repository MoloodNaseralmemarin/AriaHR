using AriaHR.Modules.Notification.Application;
using AriaHR.Modules.Notification.Application.Contracts;
using AriaHR.Modules.Notification.Application.Services;
using AriaHR.Shared.Contracts.Attendance;
using AriaHR.Shared.Contracts.Notification;
using AriaHR.Modules.Notification.Application.Repositories;
using AriaHR.Modules.Notification.Infrastructure.Persistence;
using AriaHR.Modules.Notification.Infrastructure.Repositories;
using AriaHR.Modules.Notification.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AriaHR.Modules.Notification.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddNotificationModule(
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

        services.AddDbContext<NotificationDbContext>(options =>
        {
            options.UseSqlServer(connectionString, sqlOptions =>
            {
                sqlOptions.MigrationsHistoryTable("__EFMigrationsHistory_Notification");
            });
        });

        return services.AddNotificationInfrastructure();
    }

    public static IServiceCollection AddNotificationInfrastructure(this IServiceCollection services)
    {
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<IUserDeviceRepository, UserDeviceRepository>();
        services.AddScoped<ICrossCenterPermissionRepository, CrossCenterPermissionRepository>();
        services.AddScoped<INotificationRecipientDirectory, NotificationRecipientDirectory>();
        services.AddScoped<IInternalNotificationService, InternalNotificationService>();
        services.AddScoped<IAttendanceReminderPublisher, AttendanceReminderNotificationPublisher>();

        services.AddNotificationApplication();

        return services;
    }
}
