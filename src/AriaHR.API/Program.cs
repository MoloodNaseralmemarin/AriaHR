
using System.Text;
using AriaHR.Shared.Converters;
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

var builder = WebApplication.CreateBuilder(args);


#region Common Services
builder.Services.AddHttpContextAccessor();

builder.Services.AddScoped<
    AriaHR.Shared.Services.ICurrentUserService,
    AriaHR.Shared.Services.CurrentUserService>();

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(
            new UtcDateTimeJsonConverter());
    });
#endregion

#region Module API Registration
builder.Services.AddIdentityApi();
builder.Services.AddOrganizationApi();
builder.Services.AddAttendanceApi();
builder.Services.AddSchedulingApi();
builder.Services.AddRequestsApi();
builder.Services.AddNotificationApi();
#endregion

#region Database Configuration
var connectionString =
    builder.Configuration.GetConnectionString("DefaultConnection");

if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Database connection string is not configured.");
}
#endregion

#region JWT Configuration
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

#region CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        policy
            .WithOrigins(
                "http://localhost:4200",
                "https://localhost:4200")
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});
#endregion

#region Authorization
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("SystemAdminPolicy",
        policy => policy.RequireRole("SystemAdmin"));

    options.AddPolicy("CenterManagerPolicy",
        policy => policy.RequireRole(
            "CenterManager", "SystemAdmin"));

    options.AddPolicy("EmployeePolicy",
        policy => policy.RequireRole(
            "Employee", "CenterManager", "SystemAdmin"));
});
#endregion

#region OpenAPI Configuration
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
#endregion

#region Module Infrastructure Registration
builder.Services.AddIdentityModule(
    builder.Configuration, connectionString);

builder.Services.AddOrganizationModule(
    builder.Configuration, connectionString);

builder.Services.AddAttendanceModule(
    builder.Configuration, connectionString);

builder.Services.AddSchedulingModule(
    builder.Configuration, connectionString);

builder.Services.AddRequestsModule(
    builder.Configuration, connectionString);

builder.Services.AddNotificationModule(
    builder.Configuration, connectionString);
#endregion

#region Build Application
var app = builder.Build();
#endregion

#region OpenAPI - Disabled by default in Production
var enableApiDocumentation =
    app.Environment.IsDevelopment()
    || builder.Configuration.GetValue<bool>(
        "ApiDocumentation:Enabled");

if (enableApiDocumentation)
{
    app.MapOpenApi();

    app.MapScalarApiReference(options =>
    {
        options
            .WithTitle("AriaHR API")
            .WithTheme(ScalarTheme.Default);
    });
}
#endregion

#region Middleware Pipeline
app.UseHttpsRedirection();

app.UseDefaultFiles();
app.UseStaticFiles();

app.UseRouting();

app.UseCors("Frontend");

app.UseAuthentication();
app.UseAuthorization();
#endregion

#region Controllers
app.MapControllers();
#endregion

#region Controlled Data Initialization
if (builder.Configuration.GetValue<bool>(
        "DataInitialization:RunIdentitySeed"))
{
    await app.SeedIdentityAsync();
}

if (builder.Configuration.GetValue<bool>(
        "DataInitialization:RunCenterManagerRepair"))
{
    await app.RepairUnlinkedCenterManagersAsync();
}
#endregion

#region Angular SPA Fallback
app.MapFallbackToFile("index.html");

app.Run();
#endregion

