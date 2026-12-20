using AriaHR.Modules.Reporting.API.Controllers;
using Microsoft.Extensions.DependencyInjection;

namespace AriaHR.Modules.Reporting.API;

public static class DependencyInjection
{
    public static IServiceCollection AddReportingApi(this IServiceCollection services)
    {
        services.AddControllers()
            .AddApplicationPart(typeof(EmployeeReportsController).Assembly);

        return services;
    }
}
