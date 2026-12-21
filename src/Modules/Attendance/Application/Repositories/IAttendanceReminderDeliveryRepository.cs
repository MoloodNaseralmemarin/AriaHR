using AriaHR.Modules.Attendance.Domain.Entities;

namespace AriaHR.Modules.Attendance.Application.Repositories;

public interface IAttendanceReminderDeliveryRepository
{
    Task<bool> ExistsAsync(Guid employeeId, DateOnly date, string kind, int stage, CancellationToken cancellationToken = default);
    Task AddAsync(AttendanceReminderDelivery entity, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}