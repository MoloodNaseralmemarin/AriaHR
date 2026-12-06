
using System.Text;

using AriaHR.Shared.Converters;
using AriaHR.Shared.Services;

using AriaHR.Modules.Attendance.API;
using AriaHR.Modules.Attendance.Infrastructure;

using AriaHR.Modules.Scheduling.API;
using AriaHR.Modules.Scheduling.Infrastructure;

using AriaHR.Modules.Identity.API;
using AriaHR.Modules.Identity.Infrastructure;

using AriaHR.Modules.Organization.API;
using AriaHR.Modules.Organization.Infrastructure;

using AriaHR.Modules.Notification.API;
using AriaHR.Modules.Notification.Infrastructure;

using AriaHR.Modules.Requests.API;
using AriaHR.Modules.Requests.Infrastructure;

using AriaHR.API.DataRepair;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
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
