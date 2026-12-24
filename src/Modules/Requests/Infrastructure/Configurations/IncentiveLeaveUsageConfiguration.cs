using AriaHR.Modules.Requests.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AriaHR.Modules.Requests.Infrastructure.Configurations;

public sealed class IncentiveLeaveUsageConfiguration : IEntityTypeConfiguration<IncentiveLeaveUsage>
{
    public void Configure(EntityTypeBuilder<IncentiveLeaveUsage> builder)
    {
        builder.ToTable("IncentiveLeaveUsages");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.OrganizationId).IsRequired();
        builder.Property(x => x.EmployeeId).IsRequired();
        builder.Property(x => x.EntitlementId).IsRequired();
        builder.Property(x => x.UsageType).IsRequired().HasConversion<int>();
        builder.Property(x => x.Amount).IsRequired().HasColumnType("decimal(18,2)");
        builder.Property(x => x.Date).IsRequired();
        builder.Property(x => x.Status).IsRequired().HasConversion<int>();
        builder.Property(x => x.Reason).HasMaxLength(500);
        builder.Property(x => x.RejectedReason).HasMaxLength(500);
        builder.Property(x => x.IdempotencyKey).HasMaxLength(100);

        builder.HasIndex(x => x.OrganizationId);
        builder.HasIndex(x => x.EmployeeId);
        builder.HasIndex(x => x.EntitlementId);
        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => new { x.EntitlementId, x.IdempotencyKey });
    }
}