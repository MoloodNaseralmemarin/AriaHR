using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.Services;
using AriaHR.Modules.Attendance.Application.UseCases;
using AriaHR.Modules.Attendance.Domain.Entities;
using AriaHR.Modules.Attendance.Infrastructure.Persistence;
using AriaHR.Modules.Attendance.Infrastructure.Repositories;
using AriaHR.Shared.Services;
using AriaHR.Shared.Utils;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AriaHR.Modules.Attendance.Tests;

public class AttendanceDurationTests
{
    private static DateTime At(int hour, int minute, int second) =>
        new(2026, 1, 15, hour, minute, second, DateTimeKind.Utc);

    private static AttendanceRecord Record(DateTime checkIn, DateTime? checkOut) => new()
    {
        Id = Guid.NewGuid(),
        OrganizationId = Guid.NewGuid(),
        EmployeeId = Guid.NewGuid(),
        CheckInTime = checkIn,
        CheckOutTime = checkOut,
        Method = "Manual",
        Status = "Completed"
    };

    [Theory]
    [InlineData(30, 30)]
    [InlineData(45, 45)]
    [InlineData(59, 59)]
    [InlineData(60, 60)]
    [InlineData(90, 90)]
    public void Calculate_PreservesSubMinuteAndCrossMinuteDurations(int checkOutSecondOffset, int expectedSeconds)
    {
        var record = Record(At(8, 0, 0), At(8, 0, 0).AddSeconds(checkOutSecondOffset));

        var duration = AttendanceDurationCalculator.Calculate(record);

        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), duration);
        Assert.Equal(expectedSeconds, duration!.Value.TotalSeconds);
    }

    [Fact]
    public void Calculate_IncompleteRecord_ReturnsNull()
    {
        var record = Record(At(8, 0, 0), null);

        Assert.Null(AttendanceDurationCalculator.Calculate(record));
    }

    [Fact]
    public void Calculate_ReversedInterval_IsNeverNegative()
    {
        var record = Record(At(8, 5, 0), At(8, 0, 0));

        Assert.Equal(TimeSpan.Zero, AttendanceDurationCalculator.Calculate(record));
    }

    [Fact]
    public void Calculate_UsesEffectiveCorrectionTimestamps()
    {
        var record = Record(At(8, 0, 0), At(8, 0, 0).AddSeconds(30));
        record.EffectiveCheckInTimeUtc = At(8, 0, 0);
        record.EffectiveCheckOutTimeUtc = At(8, 0, 45);

        Assert.Equal(TimeSpan.FromSeconds(45), AttendanceDurationCalculator.Calculate(record));
    }

    [Fact]
    public void CalculateTotal_SumsMultipleSessionsAndSubMinuteIntervals()
    {
        var records = new[]
        {
            Record(At(8, 0, 0), At(8, 0, 30)),
            Record(At(9, 0, 0), At(9, 0, 45)),
            Record(At(10, 0, 0), At(10, 1, 30)),
            Record(At(11, 0, 0), null)
        };

        var total = AttendanceDurationCalculator.CalculateTotal(records);

        Assert.Equal(TimeSpan.FromSeconds(165), total);
    }

    [Fact]
    public void CalculateDailyTotals_GroupsSessionsByIranLocalDate()
    {
        var zone = TimezoneHelper.ResolveTimeZone(null);
        var dayOne = new DateOnly(2026, 1, 15);
        var dayTwo = new DateOnly(2026, 1, 16);
        var dayOneStartUtc = TimezoneHelper.ConvertLocalToUtc(dayOne, new TimeOnly(8, 0), zone);
        var dayTwoStartUtc = TimezoneHelper.ConvertLocalToUtc(dayTwo, new TimeOnly(8, 0), zone);

        var records = new[]
        {
            Record(dayOneStartUtc, dayOneStartUtc.AddSeconds(30)),
            Record(dayOneStartUtc.AddHours(2), dayOneStartUtc.AddHours(2).AddSeconds(45)),
            Record(dayTwoStartUtc, dayTwoStartUtc.AddSeconds(90))
        };

        var totals = AttendanceDurationCalculator.CalculateDailyTotals(records, zone);

        Assert.Equal(TimeSpan.FromSeconds(75), totals[dayOne]);
        Assert.Equal(TimeSpan.FromSeconds(90), totals[dayTwo]);
    }

    [Fact]
    public async Task Persistence_PreservesSecondPrecisionAndDurationInHistoryDto()
    {
        var options = new DbContextOptionsBuilder<AttendanceDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var db = new AttendanceDbContext(options);
        var repository = new AttendanceRecordRepository(db);
        var organizationId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();

        var record = new AttendanceRecord
        {
            Id = Guid.NewGuid(),
            OrganizationId = organizationId,
            EmployeeId = employeeId,
            CheckInTime = At(8, 0, 0),
            CheckOutTime = At(8, 0, 45),
            Method = "Manual",
            Status = "Completed"
        };
        await repository.AddAsync(record);
        await repository.SaveChangesAsync();

        var loaded = await db.AttendanceRecords.AsNoTracking().SingleAsync();

        Assert.Equal(At(8, 0, 0), loaded.CheckInTime);
        Assert.Equal(At(8, 0, 45), loaded.CheckOutTime);
        Assert.Equal(45, AttendanceDurationCalculator.Calculate(loaded)!.Value.TotalSeconds);

        var currentUser = new FixedCurrentUser(employeeId, organizationId);
        var historyUseCase = new GetMyAttendanceHistoryUseCase(
            repository,
            currentUser,
            new FixedEmployeeLookup(employeeId, organizationId));

        var history = await historyUseCase.ExecuteAsync();

        Assert.Single(history);
        Assert.Equal(45, history[0].DurationSeconds);
    }

    [Fact]
    public async Task SummaryUseCase_ReturnsDailyTotalAcrossMultipleSessions()
    {
        var options = new DbContextOptionsBuilder<AttendanceDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var db = new AttendanceDbContext(options);
        var repository = new AttendanceRecordRepository(db);
        var organizationId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();

        var day = new DateOnly(2026, 1, 15);
        var zone = TimezoneHelper.ResolveTimeZone(null);
        var startUtc = TimezoneHelper.ConvertLocalToUtc(day, new TimeOnly(8, 0), zone);

        await repository.AddAsync(new AttendanceRecord
        {
            Id = Guid.NewGuid(),
            OrganizationId = organizationId,
            EmployeeId = employeeId,
            CheckInTime = startUtc,
            CheckOutTime = startUtc.AddSeconds(30),
            Method = "Manual",
            Status = "Completed"
        });
        await repository.AddAsync(new AttendanceRecord
        {
            Id = Guid.NewGuid(),
            OrganizationId = organizationId,
            EmployeeId = employeeId,
            CheckInTime = startUtc.AddHours(1),
            CheckOutTime = startUtc.AddHours(1).AddSeconds(45),
            Method = "Manual",
            Status = "Completed"
        });
        await repository.AddAsync(new AttendanceRecord
        {
            Id = Guid.NewGuid(),
            OrganizationId = organizationId,
            EmployeeId = employeeId,
            CheckInTime = startUtc.AddHours(2),
            CheckOutTime = null,
            Method = "Manual",
            Status = "Present"
        });
        await repository.SaveChangesAsync();

        var useCase = new GetMyAttendanceSummaryUseCase(
            repository,
            new FixedCurrentUser(employeeId, organizationId),
            new FixedEmployeeLookup(employeeId, organizationId));

        var result = await useCase.ExecuteAsync();

        Assert.Single(result);
        Assert.Equal(day, result[0].Date);
        Assert.Equal(3, result[0].SessionCount);
        Assert.Equal(1, result[0].IncompleteSessionCount);
        Assert.Equal(75, result[0].TotalDurationSeconds);
    }

    private sealed class FixedCurrentUser(Guid userId, Guid organizationId) : ICurrentUserService
    {
        public Guid UserId { get; } = userId;
        public Guid? OrganizationId { get; } = organizationId;
        public IReadOnlyList<string> Roles { get; } = new List<string> { "Employee" };
        public bool IsInRole(string role) => Roles.Contains(role);
        public Guid ResolveOrganizationId(Guid? requestOrgId) => OrganizationId ?? Guid.Empty;
    }

    private sealed class FixedEmployeeLookup(Guid employeeId, Guid organizationId) : IEmployeeLookupService
    {
        public Task<(Guid EmployeeId, Guid OrganizationId)?> GetEmployeeDetailsByUserIdAsync(
            Guid userId, CancellationToken cancellationToken = default)
            => Task.FromResult<(Guid, Guid)?>((employeeId, organizationId));

        public Task<IReadOnlyDictionary<Guid, (string FirstName, string LastName, string FullName)>> GetEmployeeNamesByIdsAsync(
            IEnumerable<Guid> employeeIds, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyDictionary<Guid, (string, string, string)>>(
                new Dictionary<Guid, (string, string, string)>
                {
                    [employeeId] = ("Ali", "Ahmadi", "Ali Ahmadi")
                });
    }
}
