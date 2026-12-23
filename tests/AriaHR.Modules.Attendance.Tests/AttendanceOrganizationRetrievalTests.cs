using AriaHR.Modules.Attendance.Application;
using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.Repositories;
using AriaHR.Modules.Attendance.Application.UseCases;
using AriaHR.Modules.Attendance.Domain.Entities;
using AriaHR.Modules.Attendance.Infrastructure.Persistence;
using AriaHR.Modules.Attendance.Infrastructure.Repositories;
using AriaHR.Shared.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AriaHR.Modules.Attendance.Tests;

public class AttendanceOrganizationRetrievalTests
{
    private static AttendanceDbContext CreateDb() =>
        new(new DbContextOptionsBuilder<AttendanceDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private sealed class CurrentUser : ICurrentUserService
    {
        public Guid UserId { get; set; } = Guid.NewGuid();
        public Guid? OrganizationId { get; set; }
        public IReadOnlyList<string> Roles { get; set; } = new List<string> { "SystemAdmin" };
        public bool IsInRole(string role) => Roles.Contains(role);
        public Guid ResolveOrganizationId(Guid? requestOrgId = null) =>
            (IsInRole("SystemAdmin") ? (requestOrgId ?? OrganizationId) : OrganizationId) ?? Guid.Empty;
    }

    private sealed class EmployeeLookup : IEmployeeLookupService
    {
        public Task<(Guid EmployeeId, Guid OrganizationId)?> GetEmployeeDetailsByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
            => Task.FromResult<(Guid, Guid)?>(null);

        public Task<IReadOnlyDictionary<Guid, (string FirstName, string LastName, string FullName)>> GetEmployeeNamesByIdsAsync(
            IEnumerable<Guid> employeeIds, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyDictionary<Guid, (string, string, string)>>(new Dictionary<Guid, (string, string, string)>());
    }

    [Fact]
    public async Task GetOrganizationAttendance_ReturnsRecords_ForMatchingOrganization()
    {
        using var db = CreateDb();
        var repository = new AttendanceRecordRepository(db);
        var orgId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();

        db.AttendanceRecords.Add(new AttendanceRecord
        {
            Id = Guid.NewGuid(),
            OrganizationId = orgId,
            EmployeeId = employeeId,
            CheckInTime = new DateTime(2026, 12, 17, 8, 0, 0, DateTimeKind.Utc),
            Method = "GPS",
            Status = "Present",
            CreatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var currentUser = new CurrentUser { Roles = new List<string> { "SystemAdmin" }, OrganizationId = orgId };
        var useCase = new GetOrganizationAttendanceUseCase(repository, currentUser, new EmployeeLookup());

        var result = await useCase.ExecuteAsync(organizationId: orgId, startDate: new DateOnly(2026, 12, 17), endDate: new DateOnly(2026, 12, 17));

        Assert.Single(result);
        Assert.Equal(orgId, result[0].OrganizationId);
        Assert.Equal(employeeId, result[0].EmployeeId);
    }

    [Fact]
    public async Task GetOrganizationAttendance_ReturnsEmpty_WhenNoRecords()
    {
        using var db = CreateDb();
        var repository = new AttendanceRecordRepository(db);
        var orgId = Guid.NewGuid();

        var currentUser = new CurrentUser { Roles = new List<string> { "SystemAdmin" }, OrganizationId = orgId };
        var useCase = new GetOrganizationAttendanceUseCase(repository, currentUser, new EmployeeLookup());

        var result = await useCase.ExecuteAsync(organizationId: orgId, startDate: new DateOnly(2026, 12, 17), endDate: new DateOnly(2026, 12, 17));

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetOrganizationAttendance_FiltersByDateRange()
    {
        using var db = CreateDb();
        var repository = new AttendanceRecordRepository(db);
        var orgId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();

        foreach (var day in new[] { 16, 17, 18 })
        {
            db.AttendanceRecords.Add(new AttendanceRecord
            {
                Id = Guid.NewGuid(),
                OrganizationId = orgId,
                EmployeeId = employeeId,
                CheckInTime = new DateTime(2026, 12, day, 8, 0, 0, DateTimeKind.Utc),
                Method = "GPS",
                Status = "Present",
                CreatedAtUtc = DateTime.UtcNow
            });
        }
        await db.SaveChangesAsync();

        var currentUser = new CurrentUser { Roles = new List<string> { "SystemAdmin" }, OrganizationId = orgId };
        var useCase = new GetOrganizationAttendanceUseCase(repository, currentUser, new EmployeeLookup());

        var result = await useCase.ExecuteAsync(organizationId: orgId, startDate: new DateOnly(2026, 12, 17), endDate: new DateOnly(2026, 12, 17));

        Assert.Single(result);
        Assert.Equal(17, result[0].CheckInTime.Day);
    }

    [Fact]
    public async Task GetOrganizationAttendance_InvalidOrganizationAccess_ThrowsUnauthorized()
    {
        using var db = CreateDb();
        var repository = new AttendanceRecordRepository(db);
        var managerOrgId = Guid.NewGuid();

        var currentUser = new CurrentUser { Roles = new List<string> { "CenterManager" }, OrganizationId = managerOrgId };
        var useCase = new GetOrganizationAttendanceUseCase(repository, currentUser, new EmployeeLookup());

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            useCase.ExecuteAsync(organizationId: Guid.NewGuid()));
    }

    [Fact]
    public async Task GetOrganizationAttendance_FiltersOutOtherOrganizations()
    {
        using var db = CreateDb();
        var repository = new AttendanceRecordRepository(db);
        var orgId = Guid.Parse("2437b437-28ca-461e-b867-72028237acce");
        var otherOrgId = Guid.NewGuid();
        var checkInUtc = new DateTime(2026, 12, 24, 8, 0, 0, DateTimeKind.Utc);

        db.AttendanceRecords.AddRange(
            new AttendanceRecord
            {
                Id = Guid.NewGuid(),
                OrganizationId = orgId,
                EmployeeId = Guid.NewGuid(),
                CheckInTime = checkInUtc,
                Method = "GPS",
                Status = "Present",
                CreatedAtUtc = DateTime.UtcNow
            },
            new AttendanceRecord
            {
                Id = Guid.NewGuid(),
                OrganizationId = otherOrgId,
                EmployeeId = Guid.NewGuid(),
                CheckInTime = checkInUtc,
                Method = "GPS",
                Status = "Present",
                CreatedAtUtc = DateTime.UtcNow
            });
        await db.SaveChangesAsync();

        var currentUser = new CurrentUser { Roles = new List<string> { "SystemAdmin" }, OrganizationId = orgId };
        var useCase = new GetOrganizationAttendanceUseCase(repository, currentUser, new EmployeeLookup());

        var result = await useCase.ExecuteAsync(
            organizationId: orgId,
            startDate: new DateOnly(2026, 12, 24),
            endDate: new DateOnly(2026, 12, 24));

        Assert.Single(result);
        Assert.Equal(orgId, result[0].OrganizationId);
    }

    [Fact]
    public async Task GetOrganizationAttendance_CenterManager_CanReadOwnOrganization()
    {
        using var db = CreateDb();
        var repository = new AttendanceRecordRepository(db);
        var orgId = Guid.Parse("2437b437-28ca-461e-b867-72028237acce");
        var employeeId = Guid.NewGuid();

        db.AttendanceRecords.Add(new AttendanceRecord
        {
            Id = Guid.NewGuid(),
            OrganizationId = orgId,
            EmployeeId = employeeId,
            CheckInTime = new DateTime(2026, 12, 24, 6, 30, 0, DateTimeKind.Utc),
            Method = "GPS",
            Status = "Present",
            CreatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var currentUser = new CurrentUser { Roles = new List<string> { "CenterManager" }, OrganizationId = orgId };
        var useCase = new GetOrganizationAttendanceUseCase(repository, currentUser, new EmployeeLookup());

        var result = await useCase.ExecuteAsync(
            organizationId: orgId,
            startDate: new DateOnly(2026, 12, 24),
            endDate: new DateOnly(2026, 12, 24));

        Assert.Single(result);
        Assert.Equal(employeeId, result[0].EmployeeId);
    }

    [Fact]
    public async Task GetOrganizationAttendance_SingleDay_UsesIranLocalDayBoundaries()
    {
        using var db = CreateDb();
        var repository = new AttendanceRecordRepository(db);
        var orgId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();

        // Iran is UTC+03:30. 2026-12-24 (Iran) starts at 2026-12-23T20:30:00Z and ends
        // at 2026-12-24T20:30:00Z (exclusive).
        var candidates = new[]
        {
            (Time: new DateTime(2026, 12, 23, 20, 29, 59, DateTimeKind.Utc), Included: false),
            (Time: new DateTime(2026, 12, 23, 20, 30, 0, DateTimeKind.Utc), Included: true),
            (Time: new DateTime(2026, 12, 24, 20, 29, 59, DateTimeKind.Utc), Included: true),
            (Time: new DateTime(2026, 12, 24, 20, 30, 0, DateTimeKind.Utc), Included: false)
        };

        foreach (var candidate in candidates)
        {
            db.AttendanceRecords.Add(new AttendanceRecord
            {
                Id = Guid.NewGuid(),
                OrganizationId = orgId,
                EmployeeId = employeeId,
                CheckInTime = candidate.Time,
                Method = "GPS",
                Status = "Present",
                CreatedAtUtc = DateTime.UtcNow
            });
        }
        await db.SaveChangesAsync();

        var currentUser = new CurrentUser { Roles = new List<string> { "SystemAdmin" }, OrganizationId = orgId };
        var useCase = new GetOrganizationAttendanceUseCase(repository, currentUser, new EmployeeLookup());

        var result = await useCase.ExecuteAsync(
            organizationId: orgId,
            startDate: new DateOnly(2026, 12, 24),
            endDate: new DateOnly(2026, 12, 24));

        Assert.Equal(2, result.Count);
        Assert.Contains(result, r => r.CheckInTime == new DateTime(2026, 12, 23, 20, 30, 0, DateTimeKind.Utc));
        Assert.Contains(result, r => r.CheckInTime == new DateTime(2026, 12, 24, 20, 29, 59, DateTimeKind.Utc));
    }

    [Fact]
    public async Task GetOrganizationAttendance_InvalidDateRange_ThrowsArgumentException()
    {
        using var db = CreateDb();
        var repository = new AttendanceRecordRepository(db);
        var orgId = Guid.NewGuid();

        var currentUser = new CurrentUser { Roles = new List<string> { "SystemAdmin" }, OrganizationId = orgId };
        var useCase = new GetOrganizationAttendanceUseCase(repository, currentUser, new EmployeeLookup());

        await Assert.ThrowsAsync<ArgumentException>(() =>
            useCase.ExecuteAsync(
                organizationId: orgId,
                startDate: new DateOnly(2026, 12, 25),
                endDate: new DateOnly(2026, 12, 24)));
    }

    [Fact]
    public void ProductionCompatibilityMigration_CoversEveryMappedAttendanceColumn()
    {
        // Build the relational model only; no connection is opened.
        using var db = new AttendanceDbContext(
            new DbContextOptionsBuilder<AttendanceDbContext>()
                .UseSqlServer("Server=localhost;Database=ModelOnly;Trusted_Connection=True;TrustServerCertificate=True")
                .Options);
        var repositoryRoot = FindRepositoryRoot();
        var script = File.ReadAllText(Path.Combine(
            repositoryRoot,
            "docs",
            "production-migrations",
            "attendance-production-compatibility.sql"));
        var migration = File.ReadAllText(Path.Combine(
            repositoryRoot,
            "src",
            "Modules",
            "Attendance",
            "Infrastructure",
            "Migrations",
            "20261223110859_AddAttendanceProductionCompatibility.cs"));

        foreach (var entityType in db.Model.GetEntityTypes())
        {
            var tableName = entityType.GetTableName();
            Assert.False(string.IsNullOrWhiteSpace(tableName));

            Assert.Contains(tableName!, script, StringComparison.Ordinal);
            Assert.Contains(tableName!, migration, StringComparison.Ordinal);

            foreach (var property in entityType.GetProperties())
            {
                var columnName = property.GetColumnName();
                Assert.Contains(columnName, script, StringComparison.Ordinal);
                Assert.Contains(columnName, migration, StringComparison.Ordinal);
            }
        }
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "AriaHR.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
            ?? throw new InvalidOperationException("Could not locate the repository root (AriaHR.sln).");
    }
}
