using AriaHR.Modules.Attendance.Domain.Entities;
using AriaHR.Modules.Attendance.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AriaHR.Modules.Attendance.Infrastructure.Configurations;

public sealed class AttendanceIncompleteFlagConfiguration : IEntityTypeConfiguration<AttendanceIncompleteFlag>
{
    public void Configure(EntityTypeBuilder<AttendanceIncompleteFlag> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Status).IsRequired().HasMaxLength(50);
        builder.Property(x => x.DedupeKey).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Reason).HasConversion<int>();
        builder.HasIndex(x => x.DedupeKey).IsUnique();
        builder.HasIndex(x => new { x.OrganizationId, x.EmployeeId, x.AttendanceDate });
    }
}