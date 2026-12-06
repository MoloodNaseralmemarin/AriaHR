using System.Diagnostics;
using System.Text;

using AriaHR.Shared.Converters;
using AriaHR.Shared.Services;

using AriaHR.Modules.Attendance.API;
using AriaHR.Modules.Attendance.Infrastructure;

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

using AriaHR.API.DataRepair;
using AriaHR.API.Diagnostics;
using AriaHR.API.Health;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

using Scalar.AspNetCore;

// ============================================================
// APPLICATION BUILDER
// ============================================================

var builder = WebApplication.CreateBuilder(args);

// ============================================================
// 01. COMMON SERVICES
// ============================================================

#region 01. COMMON SERVICES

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

#endregion

// ============================================================
// 02. MODULE API REGISTRATION
// ============================================================

#region 02. MODULE API REGISTRATION

builder.Services.AddIdentityApi();
builder.Services.AddOrganizationApi();
builder.Services.AddAttendanceApi();
builder.Services.AddSchedulingApi();
builder.Services.AddRequestsApi();
builder.Services.AddNotificationApi();

#endregion

// ============================================================
// 03. DATABASE CONFIGURATION
// ============================================================

#region 03. DATABASE CONFIGURATION

var connectionString =
    builder.Configuration.GetConnectionString("DefaultConnection");

if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Database connection string is not configured.");
}

#endregion

// ============================================================
// 04. JWT CONFIGURATION
// ============================================================

#region 04. JWT CONFIGURATION

var jwtKey =
    builder.Configuration["Jwt:SecretKey"]
    ?? builder.Configuration["Jwt:Key"];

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

var jwtIssuer =
    builder.Configuration["Jwt:Issuer"] ?? "AriaHR.API";

var jwtAudience =
    builder.Configuration["Jwt:Audience"] ?? "AriaHR.Clients";

builder.Services.AddAuthentication(options =>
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

            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtKey))
        };
});

#endregion

// ============================================================
// 05. CORS CONFIGURATION
// ============================================================

#region 05. CORS CONFIGURATION

var allowedOrigins =
    builder.Configuration
        .GetSection("Cors:AllowedOrigins")
        .Get<string[]>() ?? [];

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        var origins = allowedOrigins
            .Where(origin =>
                !string.IsNullOrWhiteSpace(origin))
            .ToArray();

        if (origins.Length > 0)
        {
            policy.WithOrigins(origins);
        }
        else if (builder.Environment.IsDevelopment())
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

#endregion

// ============================================================
// 06. AUTHORIZATION POLICIES
// ============================================================

#region 06. AUTHORIZATION POLICIES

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

#endregion

// ============================================================
// 07. OPENAPI CONFIGURATION
// ============================================================

#region 07. OPENAPI CONFIGURATION

builder.Services.AddOpenApi(options =>
{
    // JWT SECURITY SCHEME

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

    // JWT SECURITY FOR AUTHORIZED OPERATIONS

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

#endregion

// ============================================================
// 07.1. HEALTH CHECKS
// ============================================================

#region 07.1. HEALTH CHECKS

// Exposes whether the SQL Server database behind the API is reachable, so a
// broken production connection string is visible without reading server logs.
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>(
        "database",
        tags: ["db", "ready"]);

#endregion

// ============================================================
// 08. MODULE INFRASTRUCTURE REGISTRATION
// ============================================================

#region 08. MODULE INFRASTRUCTURE REGISTRATION

builder.Services.AddIdentityModule(
    builder.Configuration,
    connectionString);

builder.Services.AddOrganizationModule(
    builder.Configuration,
    connectionString);

builder.Services.AddAttendanceModule(
    builder.Configuration,
    connectionString);

builder.Services.AddSchedulingModule(
    builder.Configuration,
    connectionString);

builder.Services.AddRequestsModule(
    builder.Configuration,
    connectionString);

builder.Services.AddNotificationModule(
    builder.Configuration,
    connectionString);

#endregion

// ============================================================
// 09. BUILD APPLICATION
// ============================================================

#region 09. BUILD APPLICATION

var app = builder.Build();

#endregion

// ============================================================
// 10. OPENAPI AND SCALAR CONFIGURATION
// ============================================================

#region 10. OPENAPI AND SCALAR CONFIGURATION

var enableApiDocumentation =
    app.Environment.IsDevelopment()
    || builder.Configuration.GetValue<bool>(
        "ApiDocumentation:Enabled");

if (enableApiDocumentation)
{
    // OPENAPI JSON
    app.MapOpenApi()
        .AllowAnonymous();

    // SCALAR UI
    app.MapScalarApiReference(options =>
    {
        options
            .WithTitle("AriaHR API")
            .WithTheme(ScalarTheme.Default);
    })
    .AllowAnonymous();
}

#endregion

// ============================================================
// 10.1. STARTUP DIAGNOSTICS
// ============================================================

#region 10.1. STARTUP DIAGNOSTICS (NEVER BLOCKS STARTUP)

var startupLogger = app.Services.GetRequiredService<ILogger<Program>>();

var databaseTarget = DatabaseTargetDescription.Describe(connectionString);

startupLogger.LogInformation(
    "AriaHR starting. Environment={Environment}, DatabaseTarget={DatabaseTarget}, ApiDocumentation={ApiDocumentation}.",
    app.Environment.EnvironmentName,
    databaseTarget,
    enableApiDocumentation);

// Tokens signed with the committed development key are forgeable, so a
// production deployment must not keep using it silently.
if (jwtKey.StartsWith("YOUR_DEV_SECRET_KEY", StringComparison.Ordinal))
{
    startupLogger.LogWarning(
        "Jwt:SecretKey is still the development placeholder. Set Jwt__SecretKey (at least 32 bytes) in the hosting Application Settings; otherwise issued tokens can be forged.");
}

// A missing or stale production connection string used to surface only as an
// opaque HTTP 500 on the first database call. Probe it once at startup, log the
// real reason for the hosting log file, and keep the application running.
if (builder.Configuration.GetValue("Diagnostics:VerifyDatabaseOnStartup", true))
{
    try
    {
        using var probeTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var probeScope = app.Services.CreateScope();

        var identityDb = probeScope.ServiceProvider
            .GetRequiredService<IdentityDbContext>();

        var canConnect = await identityDb.Database
            .CanConnectAsync(probeTimeout.Token);

        if (canConnect)
        {
            startupLogger.LogInformation(
                "Database connectivity check succeeded for {DatabaseTarget}.",
                databaseTarget);
        }
        else
        {
            startupLogger.LogError(
                "Database connectivity check FAILED for {DatabaseTarget}. The server was reached but the database could not be opened. Check the database name and the SQL login permissions.",
                databaseTarget);
        }
    }
    catch (Exception databaseProbeException)
    {
        startupLogger.LogError(
            databaseProbeException,
            "Database connectivity check FAILED for {DatabaseTarget}. Verify ConnectionStrings__DefaultConnection in the hosting Application Settings, SQL Server firewall access and the SQL login.",
            databaseTarget);
    }
}

#endregion

// ============================================================
// 10.2. EXCEPTION HANDLING
// ============================================================

#region 10.2. EXCEPTION HANDLING

// Must run first so every unhandled exception - including SQL Server failures -
// is logged and answered with a traceable ProblemDetails instead of an empty 500.
app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var feature = context.Features.Get<IExceptionHandlerFeature>();
        var exception = feature?.Error;
        var traceId = Activity.Current?.Id ?? context.TraceIdentifier;
        var logger = context.RequestServices
            .GetRequiredService<ILogger<Program>>();

        logger.LogError(
            exception,
            "Unhandled exception. Method={Method}, Path={Path}, TraceId={TraceId}.",
            context.Request.Method,
            context.Request.Path,
            traceId);

        if (context.Response.HasStarted)
        {
            logger.LogWarning(
                "Response had already started; the error response could not be written. TraceId={TraceId}.",
                traceId);
            return;
        }

        context.Response.Clear();
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/problem+json; charset=utf-8";

        await context.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "خطای داخلی سرور",
            Detail = "خطای غیرمنتظره‌ای رخ داد. لطفاً کمی بعد دوباره تلاش کنید.",
            Extensions = { ["traceId"] = traceId }
        });
    });
});

#endregion

// ============================================================
// 11. HTTPS AND STATIC FILES MIDDLEWARE
// ============================================================

#region 11. HTTPS AND STATIC FILES MIDDLEWARE

app.UseHttpsRedirection();

app.UseDefaultFiles();

app.UseStaticFiles();

#endregion

// ============================================================
// 12. ROUTING AND CORS MIDDLEWARE
// ============================================================

#region 12. ROUTING AND CORS MIDDLEWARE

app.UseRouting();

app.UseCors("Frontend");

#endregion

// ============================================================
// 13. AUTHENTICATION AND AUTHORIZATION MIDDLEWARE
// ============================================================

#region 13. AUTHENTICATION AND AUTHORIZATION MIDDLEWARE

app.UseAuthentication();

app.UseAuthorization();

#endregion

// ============================================================
// 14. CONTROLLERS AND DATA INITIALIZATION
// ============================================================

#region 14. CONTROLLERS AND DATA INITIALIZATION

app.MapControllers();

// IDENTITY SEED

if (builder.Configuration.GetValue<bool>(
        "DataInitialization:RunIdentitySeed"))
{
    await app.SeedIdentityAsync();
}

// CENTER MANAGER REPAIR

if (builder.Configuration.GetValue<bool>(
        "DataInitialization:RunCenterManagerRepair"))
{
    await app.RepairUnlinkedCenterManagersAsync();
}

#endregion

// ============================================================
// 14.1. HEALTH ENDPOINTS
// ============================================================

#region 14.1. HEALTH ENDPOINTS

var healthOptions = new HealthCheckOptions
{
    ResponseWriter = WriteHealthReportAsync
};

app.MapHealthChecks("/health", healthOptions)
    .AllowAnonymous();

app.MapHealthChecks("/api/health", healthOptions)
    .AllowAnonymous();

#endregion

// ============================================================
// 14.2. API NOT FOUND
// ============================================================

#region 14.2. API NOT FOUND

// Unknown API routes must answer JSON, not the Angular shell: serving
// index.html with 200 for /api/* makes a wrong URL look like a success.
app.MapFallback("/api/{**slug}", ApiNotFound);

#endregion

// ============================================================
// 15. ANGULAR SPA FALLBACK
// ============================================================

#region 15. ANGULAR SPA FALLBACK

app.MapFallbackToFile("index.html");

#endregion

// ============================================================
// 16. RUN APPLICATION
// ============================================================

#region 16. RUN APPLICATION

app.Run();

#endregion

// ============================================================
// HELPER ENDPOINTS
// ============================================================

static IResult ApiNotFound(HttpContext context)
{
    return Results.Problem(
        title: "API endpoint not found",
        detail: $"No API endpoint matches {context.Request.Method} {context.Request.Path}.",
        statusCode: StatusCodes.Status404NotFound,
        extensions: new Dictionary<string, object?>
        {
            ["traceId"] = Activity.Current?.Id ?? context.TraceIdentifier
        });
}

static async Task WriteHealthReportAsync(
    HttpContext context,
    HealthReport report)
{
    context.Response.ContentType = "application/json; charset=utf-8";

    var payload = new
    {
        status = report.Status.ToString(),
        checkedAtUtc = DateTime.UtcNow,
        environment = context.RequestServices
            .GetRequiredService<IHostEnvironment>().EnvironmentName,
        checks = report.Entries.Select(entry => new
        {
            name = entry.Key,
            status = entry.Value.Status.ToString(),
            description = entry.Value.Description,
            durationMs = (int)entry.Value.Duration.TotalMilliseconds
        })
    };

    await context.Response.WriteAsJsonAsync(payload);
}
