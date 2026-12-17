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
}
