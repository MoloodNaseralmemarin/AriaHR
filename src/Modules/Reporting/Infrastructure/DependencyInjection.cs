using AriaHR.Modules.Reporting.Application.Security;
using AriaHR.Shared.Contracts.Reporting;
using AriaHR.Modules.Reporting.Application.UseCases.GetEmployeeDirectory;
using AriaHR.Modules.Reporting.Application.UseCases.GetEmployeeHeadcount;
using AriaHR.Modules.Reporting.Application.UseCases.GetIncompleteAttendance;
using Microsoft.Extensions.DependencyInjection;

namespace AriaHR.Modules.Reporting.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddReportingInfrastructure(this IServiceCollection services)
    {
        services.AddScoped<ReportingOrganizationScopeResolver>();
        services.AddScoped<IGetEmployeeHeadcountUseCase, GetEmployeeHeadcountUseCase>();
        services.AddScoped<IGetEmployeeDirectoryUseCase, GetEmployeeDirectoryUseCase>();
        services.AddScoped<IGetIncompleteAttendanceUseCase, GetIncompleteAttendanceUseCase>();

        return services;
    }
}
