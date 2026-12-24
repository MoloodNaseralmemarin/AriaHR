using AriaHR.Modules.Requests.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AriaHR.Modules.Requests.Infrastructure.Configurations;

public sealed class LeaveBalanceConfiguration : IEntityTypeConfiguration<LeaveBalance>
{
    public void Configure(EntityTypeBuilder<LeaveBalance> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TotalDays)
            .HasPrecision(18, 2);

        builder.Property(x => x.UsedDays)
            .HasPrecision(18, 2);

        builder.Property(x => x.RemainingDays)
            .HasPrecision(18, 2);
    }
}
