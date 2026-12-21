using AriaHR.Modules.Attendance.Domain.Entities;
using AriaHR.Modules.Attendance.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AriaHR.Modules.Attendance.Infrastructure.Configurations;

public sealed class AttendanceReminderDispatchConfiguration : IEntityTypeConfiguration<AttendanceReminderDispatch>
{
    public void Configure(EntityTypeBuilder<AttendanceReminderDispatch> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.DedupeKey).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Status).HasConversion<int>();
        builder.Property(x => x.Stage).HasConversion<int>();
        builder.Property(x => x.EventType).HasConversion<int>();
        builder.Property(x => x.DeliveryChannel).HasMaxLength(20);
        builder.Property(x => x.SmsStatus).HasMaxLength(50);
        builder.Property(x => x.SmsProviderReference).HasMaxLength(200);
        builder.HasIndex(x => x.DedupeKey).IsUnique();
        builder.HasIndex(x => new { x.OrganizationId, x.EmployeeId, x.AttendanceDate });
        builder.HasIndex(x => new { x.Status, x.DueAtUtc });
    }
}