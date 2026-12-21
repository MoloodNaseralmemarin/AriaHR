using AriaHR.Modules.Attendance.Application.Repositories;
using AriaHR.Modules.Attendance.Domain.Entities;
using AriaHR.Modules.Attendance.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AriaHR.Modules.Attendance.Infrastructure.Repositories;

public class AttendanceReminderDeliveryRepository : IAttendanceReminderDeliveryRepository
{
    private readonly AttendanceDbContext _db;
    public AttendanceReminderDeliveryRepository(AttendanceDbContext db) => _db = db;

    public async Task<bool> ExistsAsync(Guid employeeId, DateOnly date, string kind, int stage, CancellationToken ct = default)
        => await _db.AttendanceReminderDeliveries.AnyAsync(x => x.EmployeeId == employeeId && x.AttendanceDate == date && x.ReminderKind == kind && x.Stage == stage, ct);

    public async Task AddAsync(AttendanceReminderDelivery entity, CancellationToken ct = default)
    {
        await _db.AttendanceReminderDeliveries.AddAsync(entity, ct);
        await _db.SaveChangesAsync(ct);
    }

    public async Task SaveChangesAsync(CancellationToken ct = default) => await _db.SaveChangesAsync(ct);
}