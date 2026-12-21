using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.UseCases;
using AriaHR.Modules.Attendance.Domain.Entities;
using AriaHR.Modules.Attendance.Infrastructure.Persistence;
using AriaHR.Modules.Attendance.Infrastructure.Repositories;
using AriaHR.Shared.Services;
using AriaHR.Shared.Utils;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AriaHR.Modules.Attendance.Tests;

public class IncompleteAttendanceReportTests
{
    private static AttendanceDbContext CreateDb() =>
        new(new DbContextOptionsBuilder<AttendanceDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private class TestCurrentUser : ICurrentUserService
    {
        public Guid UserId { get; set; } = Guid.NewGuid();
        public Guid? OrganizationId { get; set; }
        public IReadOnlyList<string> Roles { get; set; } = new List<string> { "CenterManager" };
        public bool IsInRole(string role) => Roles.Contains(role);
        public Guid ResolveOrganizationId(Guid? requestOrgId)
        {
            if (IsInRole("SystemAdmin"))
                return requestOrgId ?? OrganizationId ?? Guid.Empty;
            return OrganizationId ?? Guid.Empty;
        }
    }

    private class TestEmployeeLookup : IEmployeeLookupService
    {
        public Dictionary<Guid, (string FirstName, string LastName, string FullName)> Names { get; } = new();
        public Task<(Guid EmployeeId, Guid OrganizationId)?> GetEmployeeDetailsByUserIdAsync(Guid userId, CancellationToken ct = default)
            => Task.FromResult<(Guid, Guid)?>(null);
        public Task<IReadOnlyDictionary<Guid, (string FirstName, string LastName, string FullName)>> GetEmployeeNamesByIdsAsync(IEnumerable<Guid> ids, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyDictionary<Guid, (string, string, string)>>(Names);
    }

    [Fact]
    public async Task ReturnsOnlyIncompleteRecordsForIranLocalDate()
    {
        using var db = CreateDb();
        var repo = new AttendanceRecordRepository(db);
        var orgId = Guid.NewGuid();
        var empId = Guid.NewGuid();

        // Iran local date boundary: create a record whose UTC check-in maps to target date.
        var targetDate = new DateOnly(2026, 1, 15);
        var (startUtc, _) = TimezoneHelper.GetIranLocalDateUtcRange(targetDate);
        var checkInUtc = startUtc.AddHours(2);

        var incomplete = new AttendanceRecord
        {
            Id = Guid.NewGuid(),
            OrganizationId = orgId,
            EmployeeId = empId,
            CheckInTime = checkInUtc,
            CheckOutTime = null,
            Status = "CustomStatus",
            Method = "Manual"
        };
        var complete = new AttendanceRecord
        {
            Id = Guid.NewGuid(),
            OrganizationId = orgId,
            EmployeeId = empId,
            CheckInTime = checkInUtc,
            CheckOutTime = checkInUtc.AddHours(8),
            Status = "Present",
            Method = "Manual"
        };
        // Different date (previous day) incomplete
        var otherDate = new AttendanceRecord
        {
            Id = Guid.NewGuid(),
            OrganizationId = orgId,
            EmployeeId = empId,
            CheckInTime = startUtc.AddDays(-1).AddHours(2),
            CheckOutTime = null,
            Status = "Present",
            Method = "Manual"
        };

        db.AttendanceRecords.AddRange(incomplete, complete, otherDate);
        await db.SaveChangesAsync();

        var currentUser = new TestCurrentUser { OrganizationId = orgId, Roles = new List<string> { "CenterManager" } };
        var empLookup = new TestEmployeeLookup();
        empLookup.Names[empId] = ("Ali", "Ahmadi", "Ali Ahmadi");

        var useCase = new GetIncompleteAttendanceUseCase(repo, currentUser, empLookup);
        var result = await useCase.ExecuteAsync(organizationId: orgId, date: targetDate);

        Assert.Single(result);
        Assert.Equal(incomplete.Id, result[0].Id);
        Assert.Null(result[0].CheckOutTime);
        Assert.Equal("CustomStatus", result[0].Status);
    }

    [Fact]
    public async Task EnforcesOrganizationIsolation()
    {
        using var db = CreateDb();
        var repo = new AttendanceRecordRepository(db);
        var myOrg = Guid.NewGuid();
        var otherOrg = Guid.NewGuid();
        var empId = Guid.NewGuid();

        var nowUtc = DateTime.UtcNow;
        db.AttendanceRecords.Add(new AttendanceRecord
        {
            Id = Guid.NewGuid(),
            OrganizationId = otherOrg,
            EmployeeId = empId,
            CheckInTime = nowUtc,
            CheckOutTime = null,
            Status = "Present",
            Method = "Manual"
        });
        await db.SaveChangesAsync();

        var currentUser = new TestCurrentUser { OrganizationId = myOrg, Roles = new List<string> { "CenterManager" } };
        var useCase = new GetIncompleteAttendanceUseCase(repo, currentUser, new TestEmployeeLookup());

        var result = await useCase.ExecuteAsync(organizationId: myOrg);
        Assert.Empty(result);
    }

    [Fact]
    public async Task SystemAdmin_RequiresOrganizationId()
    {
        using var db = CreateDb();
        var repo = new AttendanceRecordRepository(db);
        var currentUser = new TestCurrentUser { OrganizationId = null, Roles = new List<string> { "SystemAdmin" } };
        var useCase = new GetIncompleteAttendanceUseCase(repo, currentUser, new TestEmployeeLookup());

        await Assert.ThrowsAsync<ArgumentException>(() => useCase.ExecuteAsync());
    }
}