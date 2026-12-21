using AriaHR.Modules.Attendance.Application.Services;
using AriaHR.Modules.Attendance.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AriaHR.Modules.Attendance.Infrastructure.Services;

/// <summary>
/// Background scheduler for attendance reminders. It runs without an HTTP request
/// or authenticated user and uses scoped services per cycle.
/// </summary>
public sealed class AttendanceReminderHostedService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<AttendanceReminderHostedService> _logger;

    public AttendanceReminderHostedService(
        IServiceScopeFactory scopeFactory,
        ILogger<AttendanceReminderHostedService> logger)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Small startup delay to let the application finish bootstrapping.
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Attendance reminder background cycle failed.");
            }

            try
            {
                await Task.Delay(Interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AttendanceDbContext>();

        // Do not fail startup or background loop when the database is unavailable.
        if (!await db.Database.CanConnectAsync(cancellationToken))
        {
            _logger.LogWarning("Attendance reminder cycle skipped because the database is not reachable.");
            return;
        }

        var reminderService = scope.ServiceProvider.GetRequiredService<AttendanceReminderService>();
        var nowUtc = DateTime.UtcNow;

        var planned = await reminderService.PlanAsync(nowUtc, cancellationToken);
        var dispatched = await reminderService.DispatchDueAsync(nowUtc, cancellationToken);

        if (planned > 0 || dispatched > 0)
        {
            _logger.LogInformation("Attendance reminder cycle completed. Planned={Planned}, Dispatched={Dispatched}.", planned, dispatched);
        }
    }
}