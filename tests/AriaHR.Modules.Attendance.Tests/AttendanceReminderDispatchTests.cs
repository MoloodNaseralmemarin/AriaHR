using AriaHR.Modules.Attendance.Application;
using AriaHR.Modules.Attendance.Application.Options;
using AriaHR.Modules.Attendance.Application.Repositories;
using AriaHR.Modules.Attendance.Application.Services;
using AriaHR.Modules.Attendance.Domain.Entities;
using AriaHR.Modules.Attendance.Domain.Enums;
using AriaHR.Modules.Attendance.Infrastructure.Persistence;
using AriaHR.Modules.Attendance.Infrastructure.Repositories;
using AriaHR.Shared.Contracts.Attendance;
using AriaHR.Shared.Contracts.Notification;
using AriaHR.Shared.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AriaHR.Modules.Attendance.Tests;

public class AttendanceReminderDispatchTests
{
    private static AttendanceDbContext InMemoryDb() =>
        new(new DbContextOptionsBuilder<AttendanceDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private class FakeScheduleLookup : IAttendanceScheduleLookupService
    {
        public Task<IReadOnlyList<AttendanceScheduleEntry>> GetAssignmentsForDateAsync(Guid? organizationId, DateOnly date, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<AttendanceScheduleEntry>>(Array.Empty<AttendanceScheduleEntry>());
        public Task<IReadOnlyList<AttendanceScheduleEntry>> GetAssignmentsForEmployeeBetweenAsync(Guid employeeId, DateOnly startDate, DateOnly endDate, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<AttendanceScheduleEntry>>(Array.Empty<AttendanceScheduleEntry>());
        public Task<bool> IsHolidayAsync(Guid organizationId, DateOnly date, CancellationToken ct = default) => Task.FromResult(false);
    }

    private class FakeEmployeeDirectory : IAttendanceEmployeeDirectory
    {
        public Guid? UserId { get; set; } = Guid.NewGuid();
        public Task<Guid?> GetUserIdForEmployeeAsync(Guid employeeId, CancellationToken ct = default) => Task.FromResult(UserId);
        public Task<IReadOnlyDictionary<Guid, Guid>> GetUserIdsForEmployeesAsync(IEnumerable<Guid> employeeIds, CancellationToken ct = default) => Task.FromResult<IReadOnlyDictionary<Guid, Guid>>(new Dictionary<Guid, Guid>());
        public Task<Guid?> GetUserIdForManagerAsync(Guid managerId, CancellationToken ct = default) => Task.FromResult<Guid?>(null);
    }

    private class FakePublisher : IAttendanceReminderPublisher
    {
        public bool ShouldFail { get; set; }
        public Task<Guid> PublishAsync(AttendanceReminderMessage message, CancellationToken ct = default)
        {
            if (ShouldFail) throw new InvalidOperationException("publisher unavailable");
            return Task.FromResult(Guid.NewGuid());
        }
    }

    private static AttendanceReminderDispatch SeedDispatch(AttendanceDbContext db, Guid employeeId, Guid userId)
    {
        var dispatch = new AttendanceReminderDispatch
        {
            Id = Guid.NewGuid(),
            OrganizationId = Guid.NewGuid(),
            EmployeeId = employeeId,
            ShiftId = Guid.NewGuid(),
            ShiftAssignmentId = Guid.NewGuid(),
            AttendanceDate = DateOnly.FromDateTime(DateTime.UtcNow),
            Stage = ReminderStage.CheckInFirst,
            DueAtUtc = DateTime.UtcNow.AddMinutes(-1),
            Status = ReminderStatus.Pending,
            DedupeKey = $"key-{Guid.NewGuid()}",
            CreatedAtUtc = DateTime.UtcNow
        };
        db.AttendanceReminderDispatches.Add(dispatch);
        db.SaveChanges();
        return dispatch;
    }

    [Fact]
    public async Task DispatchDue_MissingNotificationInfrastructure_RecordsFailure()
    {
        using var db = InMemoryDb();
        var repo = new AttendanceReminderRepository(db);
        var attendanceRepo = new AttendanceRecordRepository(db);
        var employeeId = Guid.NewGuid();
        var dispatch = SeedDispatch(db, employeeId, Guid.NewGuid());

        var service = new AttendanceReminderService(
            new FakeScheduleLookup(),
            repo,
            attendanceRepo,
            null,
            new FakeEmployeeDirectory(),
            null,
            new AttendanceReminderOptions { MaxAttempts = 0 },
            null,
            null);

        var processed = await service.DispatchDueAsync(DateTime.UtcNow, default);

        Assert.Equal(0, processed);
        var saved = await db.AttendanceReminderDispatches.FindAsync(dispatch.Id);
        Assert.Equal(ReminderStatus.Failed, saved!.Status);
        Assert.Contains("unavailable", saved.LastError ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task DispatchDue_Success_MarksSentAndNotificationId()
    {
        using var db = InMemoryDb();
        var repo = new AttendanceReminderRepository(db);
        var attendanceRepo = new AttendanceRecordRepository(db);
        var employeeId = Guid.NewGuid();
        var dispatch = SeedDispatch(db, employeeId, Guid.NewGuid());

        var service = new AttendanceReminderService(
            new FakeScheduleLookup(),
            repo,
            attendanceRepo,
            new FakePublisher(),
            new FakeEmployeeDirectory(),
            null,
            new AttendanceReminderOptions { MaxAttempts = 3 },
            null,
            null);

        var processed = await service.DispatchDueAsync(DateTime.UtcNow, default);

        Assert.Equal(1, processed);
        var saved = await db.AttendanceReminderDispatches.FindAsync(dispatch.Id);
        Assert.Equal(ReminderStatus.Sent, saved!.Status);
        Assert.NotNull(saved.SentAtUtc);
        Assert.NotNull(saved.NotificationId);
    }

    [Fact]
    public async Task DispatchDue_FailedPublisher_RecordsFailureAndRetry()
    {
        using var db = InMemoryDb();
        var repo = new AttendanceReminderRepository(db);
        var attendanceRepo = new AttendanceRecordRepository(db);
        var employeeId = Guid.NewGuid();
        var dispatch = SeedDispatch(db, employeeId, Guid.NewGuid());

        var service = new AttendanceReminderService(
            new FakeScheduleLookup(),
            repo,
            attendanceRepo,
            new FakePublisher { ShouldFail = true },
            new FakeEmployeeDirectory(),
            null,
            new AttendanceReminderOptions { MaxAttempts = 0 },
            null,
            null);

        var processed = await service.DispatchDueAsync(DateTime.UtcNow, default);

        Assert.Equal(0, processed);
        var saved = await db.AttendanceReminderDispatches.FindAsync(dispatch.Id);
        Assert.Equal(ReminderStatus.Failed, saved!.Status);
        Assert.NotNull(saved.LastError);
    }

    [Fact]
    public async Task DispatchDue_InvalidEmployeeReference_Fails()
    {
        using var db = InMemoryDb();
        var repo = new AttendanceReminderRepository(db);
        var attendanceRepo = new AttendanceRecordRepository(db);
        var employeeId = Guid.NewGuid();
        var dispatch = SeedDispatch(db, employeeId, Guid.NewGuid());

        var dir = new FakeEmployeeDirectory { UserId = null };
        var service = new AttendanceReminderService(
            new FakeScheduleLookup(),
            repo,
            attendanceRepo,
            new FakePublisher(),
            dir,
            null,
            new AttendanceReminderOptions { MaxAttempts = 0 },
            null,
            null);

        var processed = await service.DispatchDueAsync(DateTime.UtcNow, default);

        Assert.Equal(0, processed);
        var saved = await db.AttendanceReminderDispatches.FindAsync(dispatch.Id);
        Assert.Equal(ReminderStatus.Failed, saved!.Status);
        Assert.Contains("user account", saved.LastError ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task DuplicateDispatchPrevention_DispatchExists()
    {
        using var db = InMemoryDb();
        var repo = new AttendanceReminderRepository(db);
        var key = "dup-key-2";
        await repo.AddDispatchAsync(new AttendanceReminderDispatch
        {
            Id = Guid.NewGuid(),
            OrganizationId = Guid.NewGuid(),
            EmployeeId = Guid.NewGuid(),
            ShiftId = Guid.NewGuid(),
            ShiftAssignmentId = Guid.NewGuid(),
            AttendanceDate = DateOnly.FromDateTime(DateTime.UtcNow),
            Stage = ReminderStage.CheckInFirst,
            DueAtUtc = DateTime.UtcNow,
            Status = ReminderStatus.Pending,
            DedupeKey = key,
            CreatedAtUtc = DateTime.UtcNow
        }, default);
        await repo.SaveChangesAsync(default);
        Assert.True(await repo.DispatchExistsAsync(key, default));
        Assert.False(await repo.DispatchExistsAsync("other", default));
    }

    [Fact]
    public void TryClaimForDispatch_SecondCall_ReturnsFalse()
    {
        var dispatch = new AttendanceReminderDispatch
        {
            Id = Guid.NewGuid(),
            Status = ReminderStatus.Pending,
            CreatedAtUtc = DateTime.UtcNow
        };
        var repo = new AttendanceReminderRepository(InMemoryDb());
        Assert.True(repo.TryClaimForDispatch(dispatch));
        Assert.False(repo.TryClaimForDispatch(dispatch));
    }

    [Fact]
    public async Task RetryBehavior_EventualFailure()
    {
        using var db = InMemoryDb();
        var repo = new AttendanceReminderRepository(db);
        var attendanceRepo = new AttendanceRecordRepository(db);
        var employeeId = Guid.NewGuid();
        var dispatch = SeedDispatch(db, employeeId, Guid.NewGuid());

        var service = new AttendanceReminderService(
            new FakeScheduleLookup(),
            repo,
            attendanceRepo,
            new FakePublisher { ShouldFail = true },
            new FakeEmployeeDirectory(),
            null,
            new AttendanceReminderOptions { MaxAttempts = 2 },
            null,
            null);

        // attempts: 1,2,3 -> fail on third (3 > 2)
        await service.DispatchDueAsync(DateTime.UtcNow, default);
        // reset status to pending for retry simulation by re-claim? It is pending after first.
        await service.DispatchDueAsync(DateTime.UtcNow, default);
        await service.DispatchDueAsync(DateTime.UtcNow, default);

        var saved = await db.AttendanceReminderDispatches.FindAsync(dispatch.Id);
        Assert.Equal(ReminderStatus.Failed, saved!.Status);
    }
}
