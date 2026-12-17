using AriaHR.Modules.Organization.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AriaHR.Modules.Organization.Infrastructure.Configurations;

public sealed class DeviceReplacementRequestConfiguration : IEntityTypeConfiguration<DeviceReplacementRequest>
{
    public void Configure(EntityTypeBuilder<DeviceReplacementRequest> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.EmployeeId)
            .IsRequired();

        builder.Property(x => x.OldTrustedDeviceId)
            .IsRequired();

        builder.Property(x => x.NewDeviceId)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(x => x.ReplacementReason)
            .IsRequired()
            .HasMaxLength(500);

        builder.Property(x => x.Status)
            .IsRequired();

        builder.Property(x => x.RejectionReason)
            .HasMaxLength(500);

        // An employee cannot have multiple pending requests
        builder.HasIndex(x => new { x.EmployeeId, x.Status })
            .IsUnique()
            .HasFilter("[Status] = 'Pending'");

        builder.HasOne(x => x.Employee)
            .WithMany()
            .HasForeignKey(x => x.EmployeeId)
            .OnDelete(DeleteBehavior.Cascade);

        // Index for querying pending requests by center
        builder.HasIndex(x => new { x.OrganizationId, x.Status });
    }
}