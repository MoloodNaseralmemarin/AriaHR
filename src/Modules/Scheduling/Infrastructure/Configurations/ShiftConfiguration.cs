using AriaHR.Modules.Scheduling.Application.Shifts;
using AriaHR.Modules.Scheduling.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AriaHR.Modules.Scheduling.Infrastructure.Configurations;

public sealed class ShiftConfiguration : IEntityTypeConfiguration<Shift>
{
    public void Configure(EntityTypeBuilder<Shift> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(ShiftTimeRules.MaxShiftNameLength);

        // Optimistic concurrency: two admins editing the same shift cannot silently overwrite each other.
        builder.Property(x => x.UpdatedAtUtc)
            .IsConcurrencyToken();

        builder.HasIndex(x => new { x.OrganizationId, x.Name })
            .IsUnique()
            .HasFilter("[IsDeleted] = 0")
            .HasDatabaseName("IX_Shifts_OrganizationId_Name");

        builder.HasIndex(x => new { x.OrganizationId, x.IsActive })
            .HasFilter("[IsDeleted] = 0")
            .HasDatabaseName("IX_Shifts_OrganizationId_IsActive");

        builder.HasMany(x => x.ShiftAssignments)
            .WithOne(x => x.Shift)
            .HasForeignKey(x => x.ShiftId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
