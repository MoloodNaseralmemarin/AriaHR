using AriaHR.Modules.Requests.Domain.Entities;
using AriaHR.Modules.Requests.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AriaHR.Modules.Requests.Tests;

public sealed class RequestDecimalPrecisionTests
{
    [Fact]
    public void LeaveBalance_DayValues_UseTwoDecimalPlaces()
    {
        using var db = CreateDbContext();

        var entity = db.Model.FindEntityType(typeof(LeaveBalance))!;

        AssertPrecision(entity.FindProperty(nameof(LeaveBalance.TotalDays))!, 18, 2);
        AssertPrecision(entity.FindProperty(nameof(LeaveBalance.UsedDays))!, 18, 2);
        AssertPrecision(entity.FindProperty(nameof(LeaveBalance.RemainingDays))!, 18, 2);
    }

    [Fact]
    public void MissionRequest_EstimatedCost_UsesTwoDecimalPlaces()
    {
        using var db = CreateDbContext();

        var property = db.Model
            .FindEntityType(typeof(MissionRequest))!
            .FindProperty(nameof(MissionRequest.EstimatedCost))!;

        AssertPrecision(property, 18, 2);
    }

    private static RequestsDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<RequestsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new RequestsDbContext(options);
    }

    private static void AssertPrecision(
        Microsoft.EntityFrameworkCore.Metadata.IProperty property,
        int precision,
        int scale)
    {
        Assert.Equal(precision, property.GetPrecision());
        Assert.Equal(scale, property.GetScale());
    }
}
