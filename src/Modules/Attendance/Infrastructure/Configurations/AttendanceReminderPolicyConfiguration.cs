using AriaHR.Modules.Attendance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AriaHR.Modules.Attendance.Infrastructure.Configurations;

public sealed class AttendanceReminderPolicyConfiguration : IEntityTypeConfiguration<AttendanceReminderPolicy>
{
    public void Configure(EntityTypeBuilder<AttendanceReminderPolicy> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.TimeZoneId).IsRequired().HasMaxLength(100);
        builder.HasIndex(x => x.OrganizationId).IsUnique();
    }
}