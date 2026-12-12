using AriaHR.Modules.Organization.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AriaHR.Modules.Organization.Infrastructure.Configurations;

public sealed class BranchConfiguration : IEntityTypeConfiguration<Branch>
{
    public void Configure(EntityTypeBuilder<Branch> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(150);

        builder.Property(x => x.Code)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(x => x.Phone)
            .HasMaxLength(20);

        builder.Property(x => x.Email)
            .HasMaxLength(254);

        // Center identity must be unique inside its organization among live centers.
        // Uniqueness is also checked (and normalized) in the application layer so the
        // API can return a clear Persian validation message.
        builder.HasIndex(x => new { x.OrganizationId, x.Name })
            .IsUnique()
            .HasDatabaseName("IX_Branches_OrganizationId_Name")
            .HasFilter("[IsDeleted] = 0");

        builder.HasIndex(x => new { x.OrganizationId, x.Code })
            .IsUnique()
            .HasDatabaseName("IX_Branches_OrganizationId_Code")
            .HasFilter("[IsDeleted] = 0");

        builder.HasIndex(x => new { x.OrganizationId, x.Email })
            .IsUnique()
            .HasDatabaseName("IX_Branches_OrganizationId_Email")
            .HasFilter("[Email] IS NOT NULL AND [IsDeleted] = 0");
    }
}
