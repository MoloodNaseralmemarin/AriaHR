using AriaHR.Modules.Attendance.Domain.Entities;
using AriaHR.Modules.Attendance.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AriaHR.Modules.Attendance.Infrastructure.Configurations;

public sealed class AttendanceCorrectionRequestConfiguration : IEntityTypeConfiguration<AttendanceCorrectionRequest>
{
    public void Configure(EntityTypeBuilder<AttendanceCorrectionRequest> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Reason).IsRequired().HasMaxLength(1000);
        builder.Property(x => x.Status).HasConversion<int>();
        builder.Property(x => x.CorrectionType).HasConversion<int>();
        builder.HasIndex(x => new { x.OrganizationId, x.EmployeeId, x.AttendanceDate });
    }
}