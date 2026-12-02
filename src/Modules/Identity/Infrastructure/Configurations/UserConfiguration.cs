using AriaHR.Modules.Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AriaHR.Modules.Identity.Infrastructure.Configurations;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");

        builder.HasKey(x => x.Id);


        builder.Property(x => x.Email)
            .HasMaxLength(256)
            .IsRequired(false);

        // The address is optional and an employee deletion soft-deletes the user while
        // retaining the address for audit, so the index covers live users only and
        // matches the filters already applied by the database migrations.
        builder.HasIndex(x => x.Email)
            .IsUnique()
            .HasFilter("[Email] IS NOT NULL AND [IsDeleted] = 0");

        builder.Property(x => x.PhoneNumber)
            .HasMaxLength(20)
            .IsRequired(false);

        // Phone numbers stay reserved even for removed users: they identify the
        // account, so reuse is refused by both the application and the index.
        builder.HasIndex(x => x.PhoneNumber)
            .IsUnique()
            .HasFilter("[PhoneNumber] IS NOT NULL");

        builder.Property(x => x.Gender)
            .HasMaxLength(50)
            .IsRequired(false);
    }
}
