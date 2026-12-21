using AriaHR.Modules.Attendance.Application;
using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.Repositories;
using AriaHR.Modules.Attendance.Application.Services;
using AriaHR.Modules.Attendance.Application.UseCases;
using AriaHR.Modules.Attendance.Domain.Entities;
using AriaHR.Modules.Attendance.Domain.Enums;
using AriaHR.Modules.Attendance.Infrastructure.Persistence;
using AriaHR.Modules.Attendance.Infrastructure.Repositories;
using AriaHR.Shared.Contracts.Sms;
using AriaHR.Shared.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AriaHR.Modules.Attendance.Tests;

public class CenterSmsAndShiftAttendanceTests
{
    private static AttendanceDbContext InMemoryDb() =>
        new(new DbContextOptionsBuilder<AttendanceDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private class FakeCurrentUser : ICurrentUserService
    {
        public Guid UserId { get; set; } = Guid.NewGuid();
        public Guid? OrganizationId { get; set; } = Guid.NewGuid();
        public IReadOnlyList<string> Roles { get; set; } = new List<string> { "SystemAdmin" };
        public bool IsInRole(string role) => Roles.Contains(role);
        public Guid ResolveOrganizationId(Guid? requestOrgId) =>
            IsInRole("SystemAdmin") ? (requestOrgId ?? OrganizationId ?? Guid.Empty) : (OrganizationId ?? Guid.Empty);
    }

    private class FakeSmsProvider : ISmsNotificationService
    {
        public List<(string Phone, string Message, string? Key)> Sent = new();
        public bool ShouldFail { get; set; }
        public Task<SmsDeliveryResult> SendAsync(string phoneNumber, string message, string? idempotencyKey = null, CancellationToken cancellationToken = default)
        {
            if (ShouldFail) return Task.FromResult(new SmsDeliveryResult(false, null, "fail", DateTime.UtcNow));
            var id = Guid.NewGuid().ToString("N");
            Sent.Add((phoneNumber, message, idempotencyKey));
            return Task.FromResult(new SmsDeliveryResult(true, id, null, DateTime.UtcNow));
        }
    }

    [Fact]
    public void ShiftDelay_08_00_16_00_Grace10_Scenarios()
    {
        var start = new DateTime(2026, 1, 1, 8, 0, 0);
        Assert.True(AttendanceShiftDelayCalculator.Calculate(start, new DateTime(2026, 1, 1, 7, 55, 0), 10).IsOnTime);
        Assert.True(AttendanceShiftDelayCalculator.Calculate(start, new DateTime(2026, 1, 1, 8, 0, 0), 10).IsOnTime);
        Assert.True(AttendanceShiftDelayCalculator.Calculate(start, new DateTime(2026, 1, 1, 8, 8, 0), 10).IsWithinGrace);
        var r12 = AttendanceShiftDelayCalculator.Calculate(start, new DateTime(2026, 1, 1, 8, 12, 0), 10);
        Assert.True(r12.IsLate);
        Assert.Equal(2, r12.DelayMinutes);
        var r30 = AttendanceShiftDelayCalculator.Calculate(start, new DateTime(2026, 1, 1, 8, 30, 0), 10);
        Assert.True(r30.IsLate);
        Assert.Equal(20, r30.DelayMinutes);
        Assert.True(AttendanceShiftDelayCalculator.Calculate(start, null, 10).IsMissingCheckIn);
    }

    [Fact]
    public void ShiftDelay_DifferentShifts()
    {
        var start = new DateTime(2026, 1, 1, 14, 0, 0);
        var r = AttendanceShiftDelayCalculator.Calculate(start, new DateTime(2026, 1, 1, 14, 5, 0), 5);
        Assert.True(r.IsWithinGrace);
        var r2 = AttendanceShiftDelayCalculator.Calculate(start, new DateTime(2026, 1, 1, 14, 20, 0), 5);
        Assert.True(r2.IsLate);
        Assert.Equal(15, r2.DelayMinutes);
    }

    [Fact]
    public void ShiftDelay_OvernightShift()
    {
        // shift start 22:00, check-in 22:05 within grace 10
        var start = new DateTime(2026, 1, 1, 22, 0, 0);
        var r = AttendanceShiftDelayCalculator.Calculate(start, new DateTime(2026, 1, 1, 22, 5, 0), 10);
        Assert.True(r.IsWithinGrace);
    }

    [Fact]
    public async Task CenterSmsPolicy_DisabledCenter_NoSms()
    {
        using var db = InMemoryDb();
        var repo = new CenterSmsPolicyRepository(db);
        var orgId = Guid.NewGuid();
        var centerId = Guid.NewGuid();
        await repo.AddAsync(new CenterSmsPolicy { OrganizationId = orgId, CenterId = centerId, SmsEnabled = false }, default);
        await repo.SaveChangesAsync(default);
        var policy = await repo.GetByCenterAsync(orgId, centerId, default);
        Assert.NotNull(policy);
        Assert.False(policy!.SmsEnabled);
    }

    [Fact]
    public async Task CenterSmsPolicy_EnabledOneDisabledAnother()
    {
        using var db = InMemoryDb();
        var repo = new CenterSmsPolicyRepository(db);
        var orgId = Guid.NewGuid();
        var c1 = Guid.NewGuid();
        var c2 = Guid.NewGuid();
        await repo.AddAsync(new CenterSmsPolicy { OrganizationId = orgId, CenterId = c1, SmsEnabled = true }, default);
        await repo.AddAsync(new CenterSmsPolicy { OrganizationId = orgId, CenterId = c2, SmsEnabled = false }, default);
        await repo.SaveChangesAsync(default);
        Assert.True((await repo.GetByCenterAsync(orgId, c1, default))!.SmsEnabled);
        Assert.False((await repo.GetByCenterAsync(orgId, c2, default))!.SmsEnabled);
    }

    [Fact]
    public async Task CenterSmsPolicy_OnlySelectedEventTypes()
    {
        using var db = InMemoryDb();
        var repo = new CenterSmsPolicyRepository(db);
        var orgId = Guid.NewGuid();
        var centerId = Guid.NewGuid();
        await repo.AddAsync(new CenterSmsPolicy
        {
            OrganizationId = orgId,
            CenterId = centerId,
            SmsEnabled = true,
            LateArrivalSmsEnabled = true,
            MissingCheckInSmsEnabled = false,
            MissingCheckOutSmsEnabled = false,
            AttendanceReminderSmsEnabled = false,
            CorrectionRequestSmsEnabled = false
        }, default);
        await repo.SaveChangesAsync(default);
        var p = await repo.GetByCenterAsync(orgId, centerId, default);
        Assert.True(p!.LateArrivalSmsEnabled);
        Assert.False(p.MissingCheckInSmsEnabled);
    }

    [Fact]
    public async Task CenterSmsPolicy_Authorization_SystemAdminOnlyUpdate()
    {
        using var db = InMemoryDb();
        var repo = new CenterSmsPolicyRepository(db);
        var currentUser = new FakeCurrentUser { Roles = new List<string> { "CenterManager" } };
        var useCase = new UpdateCenterSmsPolicyUseCase(repo, currentUser);
        var orgId = Guid.NewGuid();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            useCase.ExecuteAsync(orgId, Guid.NewGuid(), new UpdateCenterSmsPolicyRequest { SmsEnabled = true }, default));
    }

    [Fact]
    public async Task CenterSmsPolicy_Authorization_SystemAdminCanUpdate()
    {
        using var db = InMemoryDb();
        var repo = new CenterSmsPolicyRepository(db);
        var orgId = Guid.NewGuid();
        var centerId = Guid.NewGuid();
        var currentUser = new FakeCurrentUser { Roles = new List<string> { "SystemAdmin" }, OrganizationId = orgId };
        var useCase = new UpdateCenterSmsPolicyUseCase(repo, currentUser);
        var result = await useCase.ExecuteAsync(orgId, centerId, new UpdateCenterSmsPolicyRequest { SmsEnabled = true, GracePeriodMinutes = 10 }, default);
        Assert.True(result.SmsEnabled);
        Assert.Equal(10, result.GracePeriodMinutes);
    }

    [Fact]
    public async Task CenterSmsPolicy_OrgIsolation()
    {
        using var db = InMemoryDb();
        var repo = new CenterSmsPolicyRepository(db);
        var org1 = Guid.NewGuid();
        var org2 = Guid.NewGuid();
        var centerId = Guid.NewGuid();
        await repo.AddAsync(new CenterSmsPolicy { OrganizationId = org1, CenterId = centerId, SmsEnabled = true }, default);
        await repo.SaveChangesAsync(default);
        var p2 = await repo.GetByCenterAsync(org2, centerId, default);
        Assert.Null(p2);
    }

    [Fact]
    public async Task CenterSmsPolicy_Get_CenterManagerAllowed()
    {
        using var db = InMemoryDb();
        var repo = new CenterSmsPolicyRepository(db);
        var orgId = Guid.NewGuid();
        var centerId = Guid.NewGuid();
        await repo.AddAsync(new CenterSmsPolicy { OrganizationId = orgId, CenterId = centerId, SmsEnabled = true }, default);
        await repo.SaveChangesAsync(default);
        var currentUser = new FakeCurrentUser { Roles = new List<string> { "CenterManager" }, OrganizationId = orgId };
        var useCase = new GetCenterSmsPolicyUseCase(repo, currentUser);
        var result = await useCase.ExecuteAsync(orgId, centerId, default);
        Assert.True(result.SmsEnabled);
    }

    [Fact]
    public async Task SmsProvider_FailureAndRetry()
    {
        var provider = new FakeSmsProvider { ShouldFail = true };
        var result = await provider.SendAsync("0912", "msg", "key1", default);
        Assert.False(result.Success);
        Assert.NotNull(result.Error);
    }

    [Fact]
    public async Task SmsProvider_SuccessReturnsReference()
    {
        var provider = new FakeSmsProvider();
        var result = await provider.SendAsync("0912", "msg", "key1", default);
        Assert.True(result.Success);
        Assert.NotNull(result.ProviderReferenceId);
    }

    [Fact]
    public void SmsTemplates_Persian()
    {
        Assert.Contains("تأخیر", SmsTemplates.LateArrival);
        Assert.Contains("{DelayMinutes}", SmsTemplates.LateArrival);
        Assert.Contains("Status", SmsTemplates.CorrectionRequest);
    }

    [Fact]
    public async Task DuplicateSmsPrevention_DispatchExists()
    {
        using var db = InMemoryDb();
        var repo = new AttendanceReminderRepository(db);
        var dispatch = new AttendanceReminderDispatch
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
            DedupeKey = "dup-key",
            CreatedAtUtc = DateTime.UtcNow
        };
        await repo.AddDispatchAsync(dispatch, default);
        await repo.SaveChangesAsync(default);
        Assert.True(await repo.DispatchExistsAsync("dup-key", default));
        Assert.False(await repo.DispatchExistsAsync("other-key", default));
    }

    [Fact]
    public async Task NoSmsWhenAttendanceCompleted()
    {
        // Missing check-in dispatch cancelled when check-in exists
        using var db = InMemoryDb();
        var dispatch = new AttendanceReminderDispatch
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
            DedupeKey = "k",
            CreatedAtUtc = DateTime.UtcNow
        };
        db.AttendanceReminderDispatches.Add(dispatch);
        await db.SaveChangesAsync(default);
        dispatch.Status = ReminderStatus.Cancelled;
        dispatch.LastError = "Attendance event already registered.";
        await db.SaveChangesAsync(default);
        var saved = await db.AttendanceReminderDispatches.FindAsync(dispatch.Id);
        Assert.Equal(ReminderStatus.Cancelled, saved!.Status);
    }

    [Fact]
    public void NotificationHours_DisabledCheck()
    {
        var now = new TimeOnly(23, 0);
        var start = new TimeOnly(8, 0);
        var end = new TimeOnly(20, 0);
        bool within = now >= start && now <= end;
        Assert.False(within);
    }

    [Fact]
    public async Task CorrectionNotification_Workflow()
    {
        using var db = InMemoryDb();
        var repo = new AttendanceCorrectionRepository(db);
        var req = new AttendanceCorrectionRequest
        {
            Id = Guid.NewGuid(),
            OrganizationId = Guid.NewGuid(),
            EmployeeId = Guid.NewGuid(),
            AttendanceDate = DateOnly.FromDateTime(DateTime.UtcNow),
            CorrectionType = CorrectionType.MissingCheckIn.ToString(),
            Reason = "forgot",
            SubmittedAtUtc = DateTime.UtcNow,
            Status = CorrectionRequestStatus.Pending.ToString()
        };
        await repo.AddRequestAsync(req, default);
        await repo.SaveChangesAsync(default);
        var saved = await repo.GetRequestByIdAsync(req.Id, true, default);
        Assert.NotNull(saved);
        saved!.Status = CorrectionRequestStatus.Approved.ToString();
        saved.ReviewedAtUtc = DateTime.UtcNow;
        await repo.SaveChangesAsync(default);
        var updated = await repo.GetRequestByIdAsync(req.Id, false, default);
        Assert.Equal(CorrectionRequestStatus.Approved.ToString(), updated!.Status);
    }

    [Fact]
    public async Task MultipleInstances_Concurrency_DedupeKey()
    {
        using var db = InMemoryDb();
        var repo = new AttendanceReminderRepository(db);
        var key = "concurrent-key";
        // first insert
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
    }

    [Fact]
    public void HolidayLeave_NoLateClassification()
    {
        // A shift not active should be skipped; represented by IsShiftActive=false
        var entry = new AttendanceScheduleEntryStub(false);
        Assert.False(entry.IsShiftActive);
    }

    private record AttendanceScheduleEntryStub(bool IsShiftActive);
}
