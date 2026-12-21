using AriaHR.Modules.Attendance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AriaHR.Modules.Attendance.Infrastructure.Configurations;

public class AttendanceReminderDeliveryConfiguration : IEntityTypeConfiguration<AttendanceReminderDelivery>
{
    public void Configure(EntityTypeBuilder<AttendanceReminderDelivery> builder)
    {
        builder.ToTable("AttendanceReminderDeliveries");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ReminderKind).IsRequired().HasMaxLength(32);
        builder.HasIndex(x => new { x.EmployeeId, x.AttendanceDate, x.ReminderKind, x.Stage }).IsUnique();
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}