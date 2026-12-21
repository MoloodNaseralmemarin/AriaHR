using System.Data.Common;
using AriaHR.Modules.Attendance.Application.Authentication;
using AriaHR.Modules.Attendance.Application.Options;
using AriaHR.Modules.Attendance.Application.Repositories;
using AriaHR.Modules.Attendance.Application.UseCases;
using AriaHR.Modules.Attendance.Infrastructure.Persistence;
using AriaHR.Modules.Attendance.Infrastructure.Repositories;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AriaHR.Modules.Attendance.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddAttendanceModule(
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

        // Shared with IdentityDbContext so the first attendance binding and the attendance write can run
        // in a single transaction.
        services.TryAddScoped<DbConnection>(_ => new SqlConnection(connectionString));

        services.AddDbContext<AttendanceDbContext>((serviceProvider, options) =>
        {
            options.UseSqlServer(serviceProvider.GetRequiredService<DbConnection>(), sqlOptions =>
            {
                sqlOptions.MigrationsHistoryTable("__EFMigrationsHistory_Attendance");
            });
        });

        services.Configure<GpsValidationOptions>(configuration.GetSection(GpsValidationOptions.SectionName));
        services.Configure<AttendancePolicyOptions>(configuration.GetSection(AttendancePolicyOptions.SectionName));

        services.AddScoped<IAttendanceRecordRepository, AttendanceRecordRepository>();
        services.AddScoped<IAttendanceCorrectionRequestRepository, AttendanceCorrectionRequestRepository>();
        services.AddScoped<IAttendanceReminderDeliveryRepository, AttendanceReminderDeliveryRepository>();
        services.AddScoped<IAttendanceReminderPolicyRepository, AttendanceReminderPolicyRepository>();
        services.AddScoped<IAttendanceAuthenticationService, AttendanceAuthenticationService>();
        services.AddScoped<ICheckInUseCase, CheckInUseCase>();
        services.AddScoped<ICheckOutUseCase, CheckOutUseCase>();
        services.AddScoped<IGetMyAttendanceStatusUseCase, GetMyAttendanceStatusUseCase>();
        services.AddScoped<IGetMyAttendanceHistoryUseCase, GetMyAttendanceHistoryUseCase>();
        services.AddScoped<IGetOrganizationAttendanceUseCase, GetOrganizationAttendanceUseCase>();
        services.AddScoped<IGetIncompleteAttendanceUseCase, GetIncompleteAttendanceUseCase>();
        services.AddScoped<ISubmitCorrectionRequestUseCase, SubmitCorrectionRequestUseCase>();
        services.AddScoped<IGetMyCorrectionRequestsUseCase, GetMyCorrectionRequestsUseCase>();
        services.AddScoped<IGetPendingCorrectionRequestsUseCase, GetPendingCorrectionRequestsUseCase>();
        services.AddScoped<IReviewCorrectionRequestUseCase, ReviewCorrectionRequestUseCase>();
        services.AddScoped<IGetIncompleteAttendanceReportUseCase, GetIncompleteAttendanceUseCase>();
        services.AddScoped<IUpdateAttendanceStatusUseCase, UpdateAttendanceStatusUseCase>();
        services.AddScoped<IScanAttendanceUseCase, ScanAttendanceUseCase>();
        services.AddScoped<IGetMyAttendanceAuthenticationConfigUseCase, GetMyAttendanceAuthenticationConfigUseCase>();
        services.AddScoped<IGetMyWorkLocationsUseCase, GetMyWorkLocationsUseCase>();

        return services;
    }
}
