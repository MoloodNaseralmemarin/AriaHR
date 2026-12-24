
using System.Diagnostics;
using System.Text;

using AriaHR.Shared.Converters;
using AriaHR.Shared.Services;

using AriaHR.Modules.Attendance.API;
using AriaHR.Modules.Attendance.Infrastructure;
using AriaHR.Modules.Attendance.Infrastructure.Persistence;

using AriaHR.Modules.Scheduling.API;
using AriaHR.Modules.Scheduling.Infrastructure;

using AriaHR.Modules.Identity.API;
using AriaHR.Modules.Identity.Infrastructure;
using AriaHR.Modules.Identity.Infrastructure.Persistence;

using AriaHR.Modules.Organization.API;
using AriaHR.Modules.Organization.Infrastructure;

using AriaHR.Modules.Notification.API;
using AriaHR.Modules.Notification.Infrastructure;

using AriaHR.Modules.Requests.API;
using AriaHR.Modules.Requests.Infrastructure;

using AriaHR.Modules.Reporting.API;
using AriaHR.Modules.Reporting.Infrastructure;

using AriaHR.API.DataRepair;
using AriaHR.API.Diagnostics;
using AriaHR.API.Health;
using AriaHR.API.Infrastructure;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

using Scalar.AspNetCore;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

// =====================================================
// 1. APPLICATION BUILDER
// =====================================================

var builder = WebApplication.CreateBuilder(args);

var configuration = builder.Configuration;
var environment = builder.Environment;

// =====================================================
// 2. COMMON SERVICES
// =====================================================

// =====================================================
// 2.1. DATA PROTECTION KEY PERSISTENCE
// =====================================================

var dataProtectionBuilder = builder.Services
    .AddDataProtection()
    .SetApplicationName("AriaHR");

if (environment.IsProduction())
{
    if (!OperatingSystem.IsWindows())
    {
        throw new InvalidOperationException(
            "Production DataProtection key protection currently requires Windows DPAPI. " +
            "Configure a certificate-based key encryptor before hosting on a non-Windows platform.");
    }

    var dataProtectionKeysPath =
        configuration["DataProtection:KeysPath"];

    if (string.IsNullOrWhiteSpace(dataProtectionKeysPath))
    {
        dataProtectionKeysPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "AriaHR",
            "DataProtection-Keys");
    }

    Directory.CreateDirectory(dataProtectionKeysPath);

    var writeProbePath = Path.Combine(
        dataProtectionKeysPath,
        $".ariahr-write-check-{Guid.NewGuid():N}");

    try
    {
        await File.WriteAllTextAsync(
            writeProbePath,
            "AriaHR DataProtection storage verification.");

        File.Delete(writeProbePath);
    }
    catch (Exception exception)
    {
        throw new InvalidOperationException(
            $"The application cannot write to the DataProtection key directory '{dataProtectionKeysPath}'. " +
            "Grant Modify permission to the IIS application pool identity.",
            exception);
    }

    dataProtectionBuilder
        .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeysPath))
        .ProtectKeysWithDpapi(protectToLocalMachine: true);
}


builder.Services.AddHttpContextAccessor();

builder.Services.AddScoped<
    ICurrentUserService,
    CurrentUserService>();

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(
            new UtcDateTimeJsonConverter());
    });

// =====================================================
// 3. MODULE API REGISTRATION
// =====================================================

builder.Services.AddIdentityApi();
builder.Services.AddOrganizationApi();
builder.Services.AddAttendanceApi();
builder.Services.AddSchedulingApi();
builder.Services.AddRequestsApi();
builder.Services.AddNotificationApi();
builder.Services.AddReportingApi();

// =====================================================
// 4. DATABASE CONFIGURATION
// =====================================================

var connectionString =
    configuration.GetConnectionString("DefaultConnection");

if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Database connection string is not configured.");
}

// =====================================================
// 5. JWT CONFIGURATION
// =====================================================

var jwtKey =
    configuration["Jwt:SecretKey"]
    ?? configuration["Jwt:Key"];

if (string.IsNullOrWhiteSpace(jwtKey))
{
    throw new InvalidOperationException(
        "JWT SecretKey is not configured.");
}

if (Encoding.UTF8.GetByteCount(jwtKey) < 32)
{
    throw new InvalidOperationException(
        "JWT SecretKey must be at least 32 bytes.");
}

if (jwtKey.StartsWith(
        "YOUR_DEV_SECRET_KEY",
        StringComparison.Ordinal))
{
    if (environment.IsProduction())
    {
        throw new InvalidOperationException(
            "Production cannot use the development JWT secret.");
    }
}

var jwtIssuer =
    configuration["Jwt:Issuer"] ?? "AriaHR.API";

var jwtAudience =
    configuration["Jwt:Audience"] ?? "AriaHR.Clients";

builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme =
            JwtBearerDefaults.AuthenticationScheme;

        options.DefaultChallengeScheme =
            JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters =
            new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,

                ValidIssuer = jwtIssuer,
                ValidAudience = jwtAudience,

                IssuerSigningKey =
                    new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(jwtKey))
            };
    });

// =====================================================
// 6. CORS CONFIGURATION
// =====================================================

var allowedOrigins =
    configuration
        .GetSection("Cors:AllowedOrigins")
        .Get<string[]>() ?? [];

var validOrigins = allowedOrigins
    .Where(origin =>
        !string.IsNullOrWhiteSpace(origin))
    .Select(origin => origin.Trim())
    .Distinct(StringComparer.OrdinalIgnoreCase)
    .ToArray();

if (environment.IsProduction() &&
    validOrigins.Length == 0)
{
    throw new InvalidOperationException(
        "Production CORS allowed origins are not configured.");
}

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        if (validOrigins.Length > 0)
        {
            policy.WithOrigins(validOrigins);
        }
        else if (environment.IsDevelopment())
        {
            policy.WithOrigins(
                "http://localhost:4200",
                "https://localhost:4200");
        }

        policy
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

// =====================================================
// 7. AUTHORIZATION POLICIES
// =====================================================

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(
        "SystemAdminPolicy",
        policy => policy.RequireRole("SystemAdmin"));

    options.AddPolicy(
        "CenterManagerPolicy",
        policy => policy.RequireRole(
            "CenterManager",
            "SystemAdmin"));

    options.AddPolicy(
        "EmployeePolicy",
        policy => policy.RequireRole(
            "Employee",
            "CenterManager",
            "SystemAdmin"));
});

// =====================================================
// 8. OPENAPI CONFIGURATION
// =====================================================

builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer(
        (document, context, cancellationToken) =>
        {
            var scheme = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "Enter JWT Bearer token"
            };

            var components =
                document.Components ??= new OpenApiComponents();

            components.SecuritySchemes ??=
                new Dictionary<string, IOpenApiSecurityScheme>();

            components.SecuritySchemes["Bearer"] = scheme;

            return Task.CompletedTask;
        });

    options.AddOperationTransformer(
        (operation, context, cancellationToken) =>
        {
            var metadata =
                context.Description.ActionDescriptor.EndpointMetadata;

            var hasAuthorize =
                metadata.OfType<IAuthorizeData>().Any();

            var hasAllowAnonymous =
                metadata.OfType<IAllowAnonymous>().Any();

            if (hasAuthorize && !hasAllowAnonymous)
            {
                operation.Security ??=
                    new List<OpenApiSecurityRequirement>();

                var requirement =
                    new OpenApiSecurityRequirement();

                var schemeReference =
                    new OpenApiSecuritySchemeReference(
                        "Bearer",
                        hostDocument: null,
                        externalResource: null);

                requirement.Add(
                    schemeReference,
                    new List<string>());

                operation.Security.Add(requirement);
            }

            return Task.CompletedTask;
        });
});

// =====================================================
// 9. HEALTH CHECKS
// =====================================================


builder.Services
    .AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>(
        "database",
        tags: ["db", "ready"]);

// =====================================================
// 10. MODULE INFRASTRUCTURE REGISTRATION
// =====================================================

builder.Services.AddScoped<
    IAttendanceTransactionCoordinator,
    AttendanceTransactionCoordinator>();

builder.Services.AddIdentityModule(
    configuration,
    connectionString);

builder.Services.AddOrganizationModule(
    configuration,
    connectionString);

builder.Services.AddAttendanceModule(
    configuration,
    connectionString);

builder.Services.AddSchedulingModule(
    configuration,
    connectionString);

builder.Services.AddRequestsModule(
    configuration,
    connectionString);

builder.Services.AddNotificationModule(
    configuration,
    connectionString);

builder.Services.AddReportingInfrastructure();

// =====================================================
// 11. BUILD APPLICATION
// =====================================================

var app = builder.Build();

// =====================================================
// 12. STARTUP DIAGNOSTICS
// =====================================================

var startupLogger =
    app.Services.GetRequiredService<ILogger<Program>>();

var databaseTarget =
    DatabaseTargetDescription.Describe(connectionString);

var enableApiDocumentation =
    configuration.GetValue<bool>(
        "ApiDocumentation:Enabled");

startupLogger.LogInformation(
    "AriaHR starting. Environment={Environment}, DatabaseTarget={DatabaseTarget}, ApiDocumentation={ApiDocumentation}",
    environment.EnvironmentName,
    databaseTarget,
    enableApiDocumentation);

// =====================================================
// 13. DATABASE CONNECTIVITY CHECK
// =====================================================

if (configuration.GetValue(
        "Diagnostics:VerifyDatabaseOnStartup",
        true))
{
    try
    {
        using var probeTimeout =
            new CancellationTokenSource(
                TimeSpan.FromSeconds(10));

        using var probeScope =
            app.Services.CreateScope();

        var identityDb =
            probeScope.ServiceProvider
                .GetRequiredService<IdentityDbContext>();

        var canConnect =
            await identityDb.Database.CanConnectAsync(
                probeTimeout.Token);

        if (canConnect)
        {
            startupLogger.LogInformation(
                "Database connectivity check succeeded for {DatabaseTarget}.",
                databaseTarget);
        }
        else
        {
            startupLogger.LogError(
                "Database connectivity check failed for {DatabaseTarget}.",
                databaseTarget);
        }
    }
    catch (Exception exception)
    {
        startupLogger.LogError(
            exception,
            "Database connectivity check failed. Verify connection string and SQL Server access.");
    }
}

// =====================================================
// 14. OPENAPI AND SCALAR
// =====================================================

if (enableApiDocumentation)
{
    app.MapOpenApi()
        .AllowAnonymous();

    app.MapScalarApiReference(options =>
    {
        options
            .WithTitle("AriaHR API")
            .WithTheme(ScalarTheme.Default);
    })
    .AllowAnonymous();
}

// =====================================================
// 15. GLOBAL EXCEPTION HANDLING
// =====================================================

app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var feature =
            context.Features.Get<IExceptionHandlerFeature>();

        var exception = feature?.Error;

        var traceId =
            Activity.Current?.Id ?? context.TraceIdentifier;

        var logger =
            context.RequestServices
                .GetRequiredService<ILogger<Program>>();

        logger.LogError(
            exception,
            "Unhandled exception. Method={Method}, Path={Path}, TraceId={TraceId}",
            context.Request.Method,
            context.Request.Path,
            traceId);

        if (context.Response.HasStarted)
        {
            logger.LogWarning(
                "Response already started. TraceId={TraceId}",
                traceId);

            return;
        }

        context.Response.Clear();

        context.Response.StatusCode =
            StatusCodes.Status500InternalServerError;

        context.Response.ContentType =
            "application/problem+json; charset=utf-8";

        await context.Response.WriteAsJsonAsync(
            new ProblemDetails
            {
                Status =
                    StatusCodes.Status500InternalServerError,

                Title = "خطای داخلی سرور",

                Detail =
                    "خطای غیرمنتظره‌ای رخ داد. لطفاً کمی بعد دوباره تلاش کنید.",

                Extensions =
                {
                    ["traceId"] = traceId
                }
            });
    });
});

// =====================================================
// 16. HTTPS AND STATIC FILES
// =====================================================

if (!environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseDefaultFiles();
app.UseStaticFiles();

// =====================================================
// 17. ROUTING AND CORS
// =====================================================

app.UseRouting();

app.UseCors("Frontend");

// =====================================================
// 18. AUTHENTICATION AND AUTHORIZATION
// =====================================================

app.UseAuthentication();

app.UseAuthorization();

// =====================================================
// 19. CONTROLLERS
// =====================================================

app.MapControllers();

// =====================================================
// 20. DATA INITIALIZATION
// =====================================================

if (configuration.GetValue<bool>(
        "DataInitialization:RunIdentitySeed"))
{
    startupLogger.LogWarning(
        "Identity seed initialization is enabled.");

    await app.SeedIdentityAsync();
}

if (configuration.GetValue<bool>(
        "DataInitialization:RunCenterManagerRepair"))
{
    startupLogger.LogWarning(
        "Center manager repair is enabled.");

    await app.RepairUnlinkedCenterManagersAsync();
}

// =====================================================
// 21. HEALTH ENDPOINTS
// =====================================================

var healthOptions = new HealthCheckOptions
{
    ResponseWriter = WriteHealthReportAsync
};

app.MapHealthChecks("/health", healthOptions)
    .AllowAnonymous();

app.MapHealthChecks("/api/health", healthOptions)
    .AllowAnonymous();

// =====================================================
// 22. API NOT FOUND
// =====================================================

app.MapFallback("/api/{**slug}", ApiNotFound);

// =====================================================
// 23. ANGULAR SPA FALLBACK
// =====================================================

app.MapFallbackToFile("index.html");

// =====================================================
// 24. RUN APPLICATION
// =====================================================

app.Run();

// =====================================================
// API NOT FOUND RESULT
// =====================================================

static IResult ApiNotFound(HttpContext context)
{
    return Results.Problem(
        title: "API endpoint not found",

        detail:
            $"No API endpoint matches {context.Request.Method} {context.Request.Path}.",

        statusCode: StatusCodes.Status404NotFound,

        extensions: new Dictionary<string, object?>
        {
            ["traceId"] =
                Activity.Current?.Id ?? context.TraceIdentifier
        });
}

// =====================================================
// HEALTH CHECK RESPONSE
// =====================================================

static async Task WriteHealthReportAsync(
    HttpContext context,
    HealthReport report)
{
    context.Response.ContentType =
        "application/json; charset=utf-8";

    var payload = new
    {
        status = report.Status.ToString(),

        checkedAtUtc = DateTime.UtcNow,

        checks = report.Entries.Select(entry => new
        {
            name = entry.Key,

            status = entry.Value.Status.ToString(),

            durationMs =
                (int)entry.Value.Duration.TotalMilliseconds
        })
    };

    await context.Response.WriteAsJsonAsync(payload);
}

// Required by WebApplicationFactory integration tests.
public partial class Program;
