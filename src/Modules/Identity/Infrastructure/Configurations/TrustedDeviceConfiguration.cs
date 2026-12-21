using AriaHR.Modules.Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AriaHR.Modules.Identity.Infrastructure.Configurations;

public sealed class TrustedDeviceConfiguration : IEntityTypeConfiguration<TrustedDevice>
{
    public void Configure(EntityTypeBuilder<TrustedDevice> builder)
    {
        builder.ToTable("IdentityTrustedDevices");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Platform)
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(x => x.DeviceName)
            .HasMaxLength(100);

        builder.Property(x => x.OsVersion)
            .HasMaxLength(50);

        builder.Property(x => x.AppVersion)
            .HasMaxLength(30);

        builder.Property(x => x.PublicKey)
            .HasMaxLength(2048)
            .IsRequired();

        builder.Property(x => x.KeyAlgorithm)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(x => x.PublicKeyThumbprint)
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(x => x.DeviceIdentifierHash)
            .HasMaxLength(64);

        builder.Property(x => x.AttestationType)
            .HasMaxLength(50);

        builder.Property(x => x.Status)
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(x => x.DeactivationReason)
            .HasMaxLength(500);

        builder.Property(x => x.ReplacementReason)
            .HasMaxLength(500);

        builder.Property(x => x.RevocationReason)
            .HasMaxLength(500);

        builder.Property(x => x.RowVersion)
            .IsRowVersion();

        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ReplacedByDevice)
            .WithMany()
            .HasForeignKey(x => x.ReplacedByDeviceId)
            .OnDelete(DeleteBehavior.Restrict);

        // Single-active-device policy per employee.
        builder.HasIndex(x => new { x.OrganizationId, x.EmployeeId })
            .IsUnique()
            .HasFilter("[Status] = 'Active' AND [IsDeleted] = 0");

        builder.HasIndex(x => x.PublicKeyThumbprint)
            .IsUnique()
            .HasFilter("[Status] = 'Active' AND [IsDeleted] = 0");

        builder.HasIndex(x => x.DeviceIdentifierHash)
            .IsUnique()
            .HasFilter("[DeviceIdentifierHash] IS NOT NULL AND [Status] = 'Active' AND [IsDeleted] = 0");

        builder.HasIndex(x => new { x.OrganizationId, x.EmployeeId, x.Status });
        builder.HasIndex(x => x.UserId);
        builder.HasIndex(x => new { x.OrganizationId, x.Status });
        builder.HasIndex(x => x.ReplacedByDeviceId);
    }
}
