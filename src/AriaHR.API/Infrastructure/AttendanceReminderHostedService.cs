using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using AriaHR.Modules.Attendance.Infrastructure.Persistence;
using AriaHR.Modules.Attendance.Domain.Entities;
using AriaHR.Modules.Scheduling.Infrastructure.Persistence;
using AriaHR.Shared.Utils;

namespace AriaHR.API.Infrastructure;

public class AttendanceReminderHostedService : BackgroundService
{
    private readonly IServiceProvider _sp;
    private readonly ILogger<AttendanceReminderHostedService> _logger;

    public AttendanceReminderHostedService(IServiceProvider sp, ILogger<AttendanceReminderHostedService> logger)
    {
        _sp = sp;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Attendance reminder processing failed.");
            }
            try
            {
                await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
            }
            catch (TaskCanceledException)
            {
                break;
            }
        }
    }

    private async Task ProcessAsync(CancellationToken ct)
    {
        using var scope = _sp.CreateScope();
        var attendanceDb = scope.ServiceProvider.GetRequiredService<AttendanceDbContext>();
        var schedulingDb = scope.ServiceProvider.GetRequiredService<SchedulingDbContext>();

        var today = TimezoneHelper.GetIranToday();
        var assignments = await schedulingDb.ShiftAssignments
            .AsNoTracking()
            .Include(a => a.Shift)
            .Where(a => !a.IsDeleted && a.Date == today)
            .ToListAsync(ct);

        foreach (var a in assignments)
        {
            if (a.Shift == null || !a.Shift.IsActive || a.Shift.IsDeleted) continue;
            // leave handling could be added here
            var records = await attendanceDb.AttendanceRecords
                .AsNoTracking()
                .Where(r => !r.IsDeleted && r.EmployeeId == a.EmployeeId && r.OrganizationId == a.OrganizationId)
                .ToListAsync(ct);
            // filter by date roughly
            // We only need existence of check-in/out for today
            var hasCheckIn = records.Any(r => TimezoneHelper.GetIranLocalComponents(r.CheckInTime).LocalDate == today);
            var hasCheckOut = records.Any(r => r.CheckOutTime.HasValue && TimezoneHelper.GetIranLocalComponents(r.CheckOutTime.Value).LocalDate == today);

            var nowUtc = DateTime.UtcNow;
            var (shiftStartUtc, _) = TimezoneHelper.GetIranLocalDateUtcRange(today);
            // approximate shift start UTC by adding shift start time
            var shiftStartLocal = today.ToDateTime(a.Shift.StartTime);
            var shiftStartU = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(shiftStartLocal, DateTimeKind.Unspecified), GetTz());
            var shiftEndLocal = today.ToDateTime(a.Shift.EndTime);
            var shiftEndU = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(shiftEndLocal, DateTimeKind.Unspecified), GetTz());

            // check-in reminders
            if (!hasCheckIn)
            {
                await TryDeliverAsync(attendanceDb, a, today, "CheckIn", 1, shiftStartU.AddMinutes(5), nowUtc, ct);
                await TryDeliverAsync(attendanceDb, a, today, "CheckIn", 2, shiftStartU.AddMinutes(15), nowUtc, ct);
            }
            if (!hasCheckOut)
            {
                await TryDeliverAsync(attendanceDb, a, today, "CheckOut", 1, shiftEndU.AddMinutes(5), nowUtc, ct);
                await TryDeliverAsync(attendanceDb, a, today, "CheckOut", 2, shiftEndU.AddMinutes(15), nowUtc, ct);
            }
        }
    }

    private static TimeZoneInfo GetTz()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("Iran Standard Time"); }
        catch { try { return TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran"); } catch { return TimeZoneInfo.CreateCustomTimeZone("x", TimeSpan.FromHours(3.5), "x", "x"); } }
    }

    private async Task TryDeliverAsync(AttendanceDbContext db, dynamic assignment, DateOnly today, string kind, int stage, DateTime scheduledUtc, DateTime nowUtc, CancellationToken ct)
    {
        if (nowUtc < scheduledUtc) return;
        var empId = (Guid)assignment.EmployeeId;
        var orgId = (Guid)assignment.OrganizationId;
        var shiftId = (Guid?)assignment.ShiftId;
        var exists = await db.AttendanceReminderDeliveries.AnyAsync(x => x.EmployeeId == empId && x.AttendanceDate == today && x.ReminderKind == kind && x.Stage == stage, ct);
        if (exists) return;
        db.AttendanceReminderDeliveries.Add(new AttendanceReminderDelivery
        {
            Id = Guid.NewGuid(),
            OrganizationId = orgId,
            EmployeeId = empId,
            ShiftId = shiftId,
            AttendanceDate = today,
            ReminderKind = kind,
            Stage = stage,
            ScheduledAtUtc = scheduledUtc,
            DeliveredAtUtc = nowUtc,
            CreatedAtUtc = nowUtc
        });
        await db.SaveChangesAsync(ct);
        _logger.LogInformation("Reminder delivered: {Kind} stage {Stage} for employee {EmployeeId}", kind, stage, empId);
        // Notification delivery prerequisite: integrate with Notification module / push infrastructure.
    }
}