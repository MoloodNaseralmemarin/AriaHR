using AriaHR.Modules.Requests.Application.Repositories;
using AriaHR.Modules.Requests.Application.UseCases.ActivateLeaveCategory;
using AriaHR.Modules.Requests.Application.UseCases.ApproveIncentiveLeaveUsage;
using AriaHR.Modules.Requests.Application.UseCases.ApproveLeaveRequest;
using AriaHR.Modules.Requests.Application.UseCases.CancelIncentiveLeaveUsage;
using AriaHR.Modules.Requests.Application.UseCases.CancelLeaveRequest;
using AriaHR.Modules.Requests.Application.UseCases.CreateIncentiveLeaveEntitlement;
using AriaHR.Modules.Requests.Application.UseCases.CreateIncentiveLeaveUsage;
using AriaHR.Modules.Requests.Application.UseCases.CreateLeaveCategory;
using AriaHR.Modules.Requests.Application.UseCases.CreateLeaveRequest;
using AriaHR.Modules.Requests.Application.UseCases.DeactivateIncentiveLeaveEntitlement;
using AriaHR.Modules.Requests.Application.UseCases.DeactivateLeaveCategory;
using AriaHR.Modules.Requests.Application.UseCases.GetIncentiveLeaveBalance;
using AriaHR.Modules.Requests.Application.UseCases.GetIncentiveLeaveEntitlementById;
using AriaHR.Modules.Requests.Application.UseCases.GetIncentiveLeaveEntitlements;
using AriaHR.Modules.Requests.Application.UseCases.GetIncentiveLeaveUsages;
using AriaHR.Modules.Requests.Application.UseCases.GetLeaveCategories;
using AriaHR.Modules.Requests.Application.UseCases.GetLeaveCategoryById;
using AriaHR.Modules.Requests.Application.UseCases.GetLeaveRequestById;
using AriaHR.Modules.Requests.Application.UseCases.GetMyLeaveRequests;
using AriaHR.Modules.Requests.Application.UseCases.GetOrganizationLeaveRequests;
using AriaHR.Modules.Requests.Application.UseCases.RejectIncentiveLeaveUsage;
using AriaHR.Modules.Requests.Application.UseCases.RejectLeaveRequest;
using AriaHR.Modules.Requests.Application.UseCases.UpdateIncentiveLeaveEntitlement;
using AriaHR.Modules.Requests.Application.UseCases.UpdateLeaveCategory;
using AriaHR.Modules.Requests.Infrastructure.Persistence;
using AriaHR.Modules.Requests.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AriaHR.Modules.Requests.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddRequestsModule(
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

        services.AddDbContext<RequestsDbContext>(options =>
        {
            options.UseSqlServer(connectionString, sqlOptions =>
            {
                sqlOptions.MigrationsHistoryTable("__EFMigrationsHistory_Requests");
            });
        });

        return services.AddRequestsInfrastructure();
    }

    public static IServiceCollection AddRequestsInfrastructure(this IServiceCollection services)
    {
        services.AddScoped<ILeaveRequestRepository, LeaveRequestRepository>();
        services.AddScoped<IMissionRequestRepository, MissionRequestRepository>();
        services.AddScoped<ILeaveCategoryRepository, LeaveCategoryRepository>();
        services.AddScoped<ILeaveBalanceRepository, LeaveBalanceRepository>();
        services.AddScoped<IIncentiveLeaveEntitlementRepository, IncentiveLeaveEntitlementRepository>();
        services.AddScoped<IIncentiveLeaveUsageRepository, IncentiveLeaveUsageRepository>();
        services.AddScoped<AriaHR.Shared.Services.ILeaveLookupService, AriaHR.Modules.Requests.Infrastructure.Services.LeaveLookupService>();

        services.AddScoped<ICreateLeaveRequestUseCase, CreateLeaveRequestUseCase>();
        services.AddScoped<IGetMyLeaveRequestsUseCase, GetMyLeaveRequestsUseCase>();
        services.AddScoped<IGetLeaveRequestByIdUseCase, GetLeaveRequestByIdUseCase>();
        services.AddScoped<ICancelLeaveRequestUseCase, CancelLeaveRequestUseCase>();
        services.AddScoped<IGetOrganizationLeaveRequestsUseCase, GetOrganizationLeaveRequestsUseCase>();
        services.AddScoped<IApproveLeaveRequestUseCase, ApproveLeaveRequestUseCase>();
        services.AddScoped<IRejectLeaveRequestUseCase, RejectLeaveRequestUseCase>();

        services.AddScoped<ICreateLeaveCategoryUseCase, CreateLeaveCategoryUseCase>();
        services.AddScoped<IGetLeaveCategoriesUseCase, GetLeaveCategoriesUseCase>();
        services.AddScoped<IGetLeaveCategoryByIdUseCase, GetLeaveCategoryByIdUseCase>();
        services.AddScoped<IUpdateLeaveCategoryUseCase, UpdateLeaveCategoryUseCase>();
        services.AddScoped<IActivateLeaveCategoryUseCase, ActivateLeaveCategoryUseCase>();
        services.AddScoped<IDeactivateLeaveCategoryUseCase, DeactivateLeaveCategoryUseCase>();

        services.AddScoped<ICreateIncentiveLeaveEntitlementUseCase, CreateIncentiveLeaveEntitlementUseCase>();
        services.AddScoped<IUpdateIncentiveLeaveEntitlementUseCase, UpdateIncentiveLeaveEntitlementUseCase>();
        services.AddScoped<IDeactivateIncentiveLeaveEntitlementUseCase, DeactivateIncentiveLeaveEntitlementUseCase>();
        services.AddScoped<IGetIncentiveLeaveEntitlementByIdUseCase, GetIncentiveLeaveEntitlementByIdUseCase>();
        services.AddScoped<IGetIncentiveLeaveEntitlementsUseCase, GetIncentiveLeaveEntitlementsUseCase>();
        services.AddScoped<ICreateIncentiveLeaveUsageUseCase, CreateIncentiveLeaveUsageUseCase>();
        services.AddScoped<IApproveIncentiveLeaveUsageUseCase, ApproveIncentiveLeaveUsageUseCase>();
        services.AddScoped<IRejectIncentiveLeaveUsageUseCase, RejectIncentiveLeaveUsageUseCase>();
        services.AddScoped<ICancelIncentiveLeaveUsageUseCase, CancelIncentiveLeaveUsageUseCase>();
        services.AddScoped<IGetIncentiveLeaveUsagesUseCase, GetIncentiveLeaveUsagesUseCase>();
        services.AddScoped<IGetIncentiveLeaveBalanceUseCase, GetIncentiveLeaveBalanceUseCase>();

        return services;
    }
}
