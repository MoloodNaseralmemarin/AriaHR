using AriaHR.Modules.Organization.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AriaHR.Modules.Organization.Infrastructure.Configurations;

public sealed class TrustedDeviceConfiguration : IEntityTypeConfiguration<TrustedDevice>
{
    public void Configure(EntityTypeBuilder<TrustedDevice> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.EmployeeId)
            .IsRequired();

        builder.Property(x => x.DeviceId)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(x => x.DeviceId)
            .IsRequired();

        builder.Property(x => x.RegisteredAtUtc)
            .IsRequired();

        builder.Property(x => x.RevokedAtUtc);

        // One active (non-revoked) trusted device per employee
        builder.HasIndex(x => new { x.EmployeeId, x.RevokedAtUtc })
            .IsUnique()
            .HasFilter("[RevokedAtUtc] IS NULL");

        builder.HasOne(x => x.Employee)
            .WithMany()
            .HasForeignKey(x => x.EmployeeId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}