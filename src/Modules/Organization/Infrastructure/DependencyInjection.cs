using AriaHR.Modules.Organization.Application.Options;
using AriaHR.Modules.Organization.Application.Repositories;
using AriaHR.Modules.Organization.Application.Services;
using AriaHR.Modules.Organization.Application.UseCases;
using AriaHR.Modules.Organization.Application.UseCases.CenterAttendanceMethod;
using AriaHR.Modules.Organization.Application.UseCases.CreateEmployee;
using AriaHR.Modules.Organization.Application.UseCases.CreateOrganization;
using AriaHR.Modules.Organization.Application.UseCases.CreateWorkLocation;
using AriaHR.Modules.Organization.Application.UseCases.GetWorkLocations;
using AriaHR.Modules.Organization.Application.UseCases.QrCode;
using AriaHR.Modules.Organization.Application.UseCases.UpdateWorkLocation;
using AriaHR.Modules.Organization.Infrastructure.Security;
using AriaHR.Modules.Organization.Application.UseCases.GetDashboardSummary;
using AriaHR.Modules.Organization.Application.UseCases.GetEmployees;
using AriaHR.Modules.Organization.Application.UseCases.GetOrganizationCenters;
using AriaHR.Modules.Organization.Application.UseCases.GetOrganizations;
using AriaHR.Modules.Organization.Application.UseCases.GetRecentActivities;
using AriaHR.Modules.Organization.Application.UseCases.GetRecentCenters;
using AriaHR.Modules.Organization.Application.UseCases.GetRecentOrganizations;
using AriaHR.Modules.Organization.Application.UseCases.GetSystemAdminDashboardOverview;
using AriaHR.Modules.Organization.Application.UseCases.GetCenterManagerDashboard;
using AriaHR.Modules.Organization.Application.UseCases.GetTotalOrganizationsCount;
using AriaHR.Modules.Organization.Infrastructure.UseCases.GetCenterManagerDashboard;
using AriaHR.Modules.Organization.Application.UseCases.UpdateCenter;
using AriaHR.Modules.Organization.Application.UseCases.UpdateCenterStatus;
using AriaHR.Modules.Organization.Application.UseCases.GetOrganizationById;
using AriaHR.Modules.Organization.Application.UseCases.UpdateOrganization;
using AriaHR.Modules.Organization.Application.UseCases.UpdateOrganizationStatus;
using AriaHR.Modules.Organization.Infrastructure.Persistence;
using AriaHR.Modules.Organization.Infrastructure.Repositories;
using AriaHR.Modules.Organization.Infrastructure.Services;
using AriaHR.Shared.Contracts.Attendance;
using AriaHR.Shared.Contracts.Reporting;
using AriaHR.Shared.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AriaHR.Modules.Organization.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddOrganizationModule(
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

        services.AddDbContext<OrganizationDbContext>(options =>
        {
            options.UseSqlServer(connectionString, sqlOptions =>
            {
                sqlOptions.MigrationsHistoryTable("__EFMigrationsHistory_Organization");
            });
        });

        services.Configure<QrCodeOptions>(configuration.GetSection(QrCodeOptions.SectionName));

        services.AddScoped<IOrganizationRepository, OrganizationRepository>();
        services.AddScoped<IBranchRepository, BranchRepository>();
        services.AddScoped<IEmployeeRepository, EmployeeRepository>();
        services.AddScoped<IWorkLocationRepository, WorkLocationRepository>();
        services.AddScoped<IQrCodeRepository, QrCodeRepository>();
        services.AddScoped<IOrganizationManagerIdentityService, OrganizationManagerIdentityService>();
        services.AddScoped<IEmployeeIdentityService, EmployeeIdentityService>();
        services.AddScoped<IOrganizationLoginLookupService, OrganizationLoginLookupService>();
        services.AddScoped<IEmployeeLookupService, EmployeeLookupService>();
        services.AddScoped<IAttendanceEmployeeDirectory, AttendanceEmployeeDirectory>();
        services.AddScoped<IEmployeeReportingReadService, EmployeeReportingReadService>();
        services.AddScoped<IOrganizationLookupService, OrganizationLookupService>();
        services.AddScoped<IWorkLocationLookupService, WorkLocationLookupService>();
        services.AddScoped<IPendingDeviceReplacementLookupService, PendingDeviceReplacementLookupService>();
        services.AddScoped<ITrustedDeviceRepository, TrustedDeviceRepository>();
        services.AddScoped<IDeviceReplacementRequestRepository>(sp =>
            new DeviceReplacementRequestRepository(
                sp.GetRequiredService<OrganizationDbContext>(),
                sp.GetRequiredService<AriaHR.Modules.Identity.Infrastructure.Persistence.IdentityDbContext>()));
        services.AddScoped<ITrustedDeviceService, TrustedDeviceService>();
        services.AddScoped<ISubmitDeviceReplacementRequestUseCase, SubmitDeviceReplacementRequest>();
        services.AddScoped<IGetDeviceReplacementRequestHistoryUseCase, GetDeviceReplacementRequestHistory>();
        services.AddScoped<ICancelDeviceReplacementRequestUseCase, CancelDeviceReplacementRequest>();
        services.AddScoped<IApproveDeviceReplacementRequestUseCase, ApproveDeviceReplacementRequest>();
        services.AddScoped<IRejectDeviceReplacementRequestUseCase, RejectDeviceReplacementRequest>();
        services.AddScoped<ICreateOrganizationUseCase, CreateOrganizationUseCase>();
        services.AddScoped<ICreateEmployeeUseCase, CreateEmployeeUseCase>();
        services.AddScoped<IGetEmployeesUseCase, GetEmployeesUseCase>();
        services.AddScoped<IQrCodeTokenService, QrCodeTokenService>();
        services.AddScoped<ICreateWorkLocationUseCase, CreateWorkLocationUseCase>();
        services.AddScoped<IUpdateWorkLocationUseCase, UpdateWorkLocationUseCase>();
        services.AddScoped<IGetWorkLocationsUseCase, GetWorkLocationsUseCase>();
        services.AddScoped<IQrCodeManagementUseCase, QrCodeManagementUseCase>();
        services.AddScoped<IGetOrganizationsDashboardSummaryUseCase, GetOrganizationsDashboardSummaryUseCase>();
        services.AddScoped<IGetTotalOrganizationsCountUseCase, GetTotalOrganizationsCountUseCase>();
        services.AddScoped<IGetRecentOrganizationsUseCase, GetRecentOrganizationsUseCase>();
        services.AddScoped<IGetRecentActivitiesUseCase, GetRecentActivitiesUseCase>();
        services.AddScoped<IGetSystemAdminDashboardOverviewUseCase, GetSystemAdminDashboardOverviewUseCase>();
        services.AddScoped<IGetRecentCentersUseCase, GetRecentCentersUseCase>();
        services.AddScoped<IGetSystemAdminRecentActivitiesUseCase, GetSystemAdminRecentActivitiesUseCase>();
        services.AddScoped<IGetOrganizationsUseCase, GetOrganizationsUseCase>();
        services.AddScoped<IGetOrganizationCentersUseCase, GetOrganizationCentersUseCase>();
        services.AddScoped<IGetOrganizationByIdUseCase, GetOrganizationByIdUseCase>();
        services.AddScoped<IUpdateOrganizationUseCase, UpdateOrganizationUseCase>();
        services.AddScoped<IUpdateOrganizationStatusUseCase, UpdateOrganizationStatusUseCase>();
        services.AddScoped<IUpdateCenterUseCase, UpdateCenterUseCase>();
        services.AddScoped<IUpdateCenterStatusUseCase, UpdateCenterStatusUseCase>();
        services.AddScoped<ICenterManagerDashboardUseCase, GetCenterManagerDashboardUseCase>();
        services.AddScoped<ICenterAttendanceMethodUseCase, CenterAttendanceMethodUseCase>();

        return services;
    }
}