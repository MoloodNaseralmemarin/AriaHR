using AriaHR.Modules.Attendance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AriaHR.Modules.Attendance.Infrastructure.Configurations;

public sealed class CenterSmsPolicyConfiguration : IEntityTypeConfiguration<CenterSmsPolicy>
{
    public void Configure(EntityTypeBuilder<CenterSmsPolicy> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.RecipientPolicy).IsRequired().HasMaxLength(50);
        builder.Property(x => x.TimeZoneId).IsRequired().HasMaxLength(100);
        builder.HasIndex(x => new { x.OrganizationId, x.CenterId }).IsUnique();
    }
}