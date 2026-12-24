using AriaHR.Modules.Requests.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AriaHR.Modules.Requests.Infrastructure.Configurations;

public sealed class IncentiveLeaveEntitlementConfiguration : IEntityTypeConfiguration<IncentiveLeaveEntitlement>
{
    public void Configure(EntityTypeBuilder<IncentiveLeaveEntitlement> builder)
    {
        builder.ToTable("IncentiveLeaveEntitlements");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.OrganizationId).IsRequired();
        builder.Property(x => x.EmployeeId).IsRequired();
        builder.Property(x => x.Period).IsRequired().HasConversion<int>();
        builder.Property(x => x.Unit).IsRequired().HasConversion<int>();
        builder.Property(x => x.AllocatedAmount).IsRequired().HasColumnType("decimal(18,2)");
        builder.Property(x => x.EffectiveStartDate).IsRequired();
        builder.Property(x => x.IsActive).IsRequired();

        builder.HasMany(x => x.Usages)
            .WithOne()
            .HasForeignKey(x => x.EntitlementId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.OrganizationId);
        builder.HasIndex(x => x.EmployeeId);
        builder.HasIndex(x => new { x.EmployeeId, x.IsActive });
    }
}