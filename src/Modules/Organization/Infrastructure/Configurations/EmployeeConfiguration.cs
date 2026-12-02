using AriaHR.Modules.Organization.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AriaHR.Modules.Organization.Infrastructure.Configurations;

public sealed class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
{
    public void Configure(EntityTypeBuilder<Employee> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.PersonnelCode)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(x => x.NationalCode)
            .HasMaxLength(20)
            .IsRequired();

        // Uniqueness is part of the employee identity rules. Application checks alone
        // cannot stop two concurrent registrations, and SQL Server cannot index an
        // nvarchar(max) column. Soft-deleted rows keep their values for audit, so the
        // indexes only cover live employees.
        builder.HasIndex(x => x.NationalCode)
            .IsUnique()
            .HasFilter("[IsDeleted] = 0");

        builder.HasIndex(x => new { x.OrganizationId, x.PersonnelCode })
            .IsUnique()
            .HasFilter("[IsDeleted] = 0");

        // Keep the plain foreign-key index: the composite unique index above is filtered
        // to live rows, so it cannot serve lookups that touch deleted employees.
        builder.HasIndex(x => x.OrganizationId);

        builder.Property(x => x.ProfileImage)
            .IsRequired(false);

        builder.Property(x => x.ProfileImageContentType)
            .HasMaxLength(100)
            .IsRequired(false);

        builder.Property(x => x.ProfileImageFileName)
            .HasMaxLength(255)
            .IsRequired(false);
    }
}
