using AriaHR.Modules.Attendance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AriaHR.Modules.Attendance.Infrastructure.Configurations;

public sealed class AttendanceCorrectionAuditConfiguration : IEntityTypeConfiguration<AttendanceCorrectionAudit>
{
    public void Configure(EntityTypeBuilder<AttendanceCorrectionAudit> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Action).IsRequired().HasMaxLength(100);
        builder.HasIndex(x => new { x.OrganizationId, x.EmployeeId });
    }
}