using AriaHR.Modules.Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AriaHR.Modules.Identity.Infrastructure.Configurations;

public sealed class TrustedDeviceHistoryConfiguration : IEntityTypeConfiguration<TrustedDeviceHistory>
{
    public void Configure(EntityTypeBuilder<TrustedDeviceHistory> builder)
    {
        builder.ToTable("TrustedDeviceHistories");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.EventType)
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(x => x.FromStatus)
            .HasMaxLength(20);

        builder.Property(x => x.ToStatus)
            .HasMaxLength(20);

        builder.Property(x => x.ActorRole)
            .HasMaxLength(50);

        builder.Property(x => x.Reason)
            .HasMaxLength(500);

        builder.Property(x => x.Metadata)
            .HasMaxLength(1000);

        builder.HasOne(x => x.TrustedDevice)
            .WithMany()
            .HasForeignKey(x => x.TrustedDeviceId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.TrustedDeviceId, x.CreatedAtUtc })
            .IsDescending(false, true);

        builder.HasIndex(x => new { x.OrganizationId, x.EmployeeId, x.CreatedAtUtc })
            .IsDescending(false, false, true);
    }
}
