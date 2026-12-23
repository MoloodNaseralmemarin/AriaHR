using AriaHR.Modules.Scheduling.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AriaHR.Modules.Scheduling.Infrastructure.Configurations;

public sealed class ShiftAssignmentConfiguration : IEntityTypeConfiguration<ShiftAssignment>
{
    public void Configure(EntityTypeBuilder<ShiftAssignment> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Status)
            .IsRequired();

        builder.HasIndex(x => new { x.EmployeeId, x.Date })
            .IsUnique()
            .HasFilter("[IsDeleted] = 0")
            .HasDatabaseName("IX_ShiftAssignments_EmployeeId_Date");

        builder.HasIndex(x => new { x.OrganizationId, x.Date })
            .HasFilter("[IsDeleted] = 0")
            .HasDatabaseName("IX_ShiftAssignments_OrganizationId_Date");
    }
}
