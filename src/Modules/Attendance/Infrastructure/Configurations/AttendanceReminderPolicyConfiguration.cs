using AriaHR.Modules.Attendance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AriaHR.Modules.Attendance.Infrastructure.Configurations;

public class AttendanceReminderPolicyConfiguration : IEntityTypeConfiguration<AttendanceReminderPolicy>
{
    public void Configure(EntityTypeBuilder<AttendanceReminderPolicy> builder)
    {
        builder.ToTable("AttendanceReminderPolicies");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.OrganizationId, x.CenterId }).IsUnique();
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}