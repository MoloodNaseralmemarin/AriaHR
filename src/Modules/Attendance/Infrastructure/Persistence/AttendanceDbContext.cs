using AriaHR.Modules.Attendance.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AriaHR.Modules.Attendance.Infrastructure.Persistence;

public sealed class AttendanceDbContext : DbContext
{
    public AttendanceDbContext(
        DbContextOptions<AttendanceDbContext> options)
        : base(options)
    {
    }

    public DbSet<AttendanceRecord> AttendanceRecords =>
        Set<AttendanceRecord>();

    public DbSet<AttendanceCorrectionRequest> AttendanceCorrectionRequests =>
        Set<AttendanceCorrectionRequest>();

    public DbSet<AttendanceCorrectionAudit> AttendanceCorrectionAudits =>
        Set<AttendanceCorrectionAudit>();

    public DbSet<AttendanceIncompleteFlag> AttendanceIncompleteFlags =>
        Set<AttendanceIncompleteFlag>();

    public DbSet<AttendanceReminderPolicy> AttendanceReminderPolicies =>
        Set<AttendanceReminderPolicy>();

    public DbSet<AttendanceReminderDispatch> AttendanceReminderDispatches =>
        Set<AttendanceReminderDispatch>();

    public DbSet<AttendanceReminderDelivery> AttendanceReminderDeliveries =>
        Set<AttendanceReminderDelivery>();

    public DbSet<CenterSmsPolicy> CenterSmsPolicies =>
        Set<CenterSmsPolicy>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(AttendanceDbContext).Assembly);
    }
}