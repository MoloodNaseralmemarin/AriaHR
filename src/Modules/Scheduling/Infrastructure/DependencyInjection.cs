using AriaHR.Modules.Scheduling.Application.Repositories;
using AriaHR.Modules.Scheduling.Application.UseCases.AssignShift;
using AriaHR.Modules.Scheduling.Application.UseCases.DefineShift;
using AriaHR.Modules.Scheduling.Application.UseCases.DeleteShift;
using AriaHR.Modules.Scheduling.Application.UseCases.GetActiveShifts;
using AriaHR.Modules.Scheduling.Application.UseCases.GetEmployeeShiftCalendar;
using AriaHR.Modules.Scheduling.Application.UseCases.ActivateShift;
using AriaHR.Modules.Scheduling.Application.UseCases.DeactivateShift;
using AriaHR.Modules.Scheduling.Application.UseCases.GetShiftById;
using AriaHR.Modules.Scheduling.Application.UseCases.UpdateShift;
using AriaHR.Modules.Scheduling.Application.UseCases.GetShiftCalendar;
using AriaHR.Modules.Scheduling.Infrastructure.Persistence;
using AriaHR.Modules.Scheduling.Infrastructure.Repositories;
using AriaHR.Modules.Scheduling.Infrastructure.Services;
using AriaHR.Shared.Contracts.Attendance;
using AriaHR.Shared.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AriaHR.Modules.Scheduling.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddSchedulingModule(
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

        services.AddDbContext<SchedulingDbContext>(options =>
        {
            options.UseSqlServer(connectionString, sqlOptions =>
            {
                sqlOptions.MigrationsHistoryTable("__EFMigrationsHistory_Scheduling");
            });
        });

        return services.AddSchedulingInfrastructure();
    }

    public static IServiceCollection AddSchedulingInfrastructure(this IServiceCollection services)
    {
        services.AddScoped<IShiftRepository, ShiftRepository>();
        services.AddScoped<IShiftAssignmentRepository, ShiftAssignmentRepository>();
        services.AddScoped<IAttendanceScheduleLookupService>(sp =>
            new AttendanceScheduleLookupService(
                sp.GetRequiredService<IShiftAssignmentRepository>(),
                sp.GetRequiredService<SchedulingDbContext>()));
        services.AddScoped<IShiftLookupService, ShiftLookupService>();

        services.AddScoped<IDefineShiftUseCase, DefineShiftUseCase>();
        services.AddScoped<IGetActiveShiftsUseCase, GetActiveShiftsUseCase>();
        services.AddScoped<IGetShiftByIdUseCase, GetShiftByIdUseCase>();
        services.AddScoped<IUpdateShiftUseCase, UpdateShiftUseCase>();
        services.AddScoped<IActivateShiftUseCase, ActivateShiftUseCase>();
        services.AddScoped<IDeactivateShiftUseCase, DeactivateShiftUseCase>();
        services.AddScoped<IDeleteShiftUseCase, DeleteShiftUseCase>();
        services.AddScoped<IAssignShiftUseCase, AssignShiftUseCase>();
        services.AddScoped<IGetShiftCalendarUseCase, GetShiftCalendarUseCase>();
        services.AddScoped<IGetEmployeeShiftCalendarUseCase, GetEmployeeShiftCalendarUseCase>();

        return services;
    }
}
