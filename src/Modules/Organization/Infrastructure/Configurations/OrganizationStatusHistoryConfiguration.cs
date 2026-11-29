using AriaHR.Modules.Organization.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AriaHR.Modules.Organization.Infrastructure.Configurations;

public sealed class OrganizationStatusHistoryConfiguration : IEntityTypeConfiguration<OrganizationStatusHistory>
{
    public void Configure(EntityTypeBuilder<OrganizationStatusHistory> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Reason)
            .HasMaxLength(1000);

        builder.HasOne(x => x.Organization)
            .WithMany(x => x.StatusHistory)
            .HasForeignKey(x => x.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.OrganizationId, x.ChangedAtUtc });
    }
}