using AriaHR.Modules.Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AriaHR.Modules.Identity.Infrastructure.Configurations;

public sealed class DeviceChallengeConfiguration : IEntityTypeConfiguration<DeviceChallenge>
{
    public void Configure(EntityTypeBuilder<DeviceChallenge> builder)
    {
        builder.ToTable("DeviceChallenges");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.NonceHash)
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(x => x.Purpose)
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(x => x.DeviceIdentifierHash)
            .HasMaxLength(64);

        builder.Property(x => x.RegistrationPublicKey)
            .HasMaxLength(2048);

        builder.Property(x => x.RegistrationKeyAlgorithm)
            .HasMaxLength(50);

        builder.Property(x => x.RegistrationPlatform)
            .HasMaxLength(20);

        builder.Property(x => x.RegistrationDeviceName)
            .HasMaxLength(100);

        builder.HasOne(x => x.TrustedDevice)
            .WithMany()
            .HasForeignKey(x => x.TrustedDeviceId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.NonceHash)
            .IsUnique();

        builder.HasIndex(x => new { x.TrustedDeviceId, x.ExpiresAtUtc });

        builder.HasIndex(x => x.DeviceIdentifierHash)
            .HasFilter("[DeviceIdentifierHash] IS NOT NULL");

        builder.HasIndex(x => x.ExpiresAtUtc)
            .HasFilter("[ConsumedAtUtc] IS NULL");
    }
}
