using AriaHR.Modules.Attendance.Domain.Entities;

namespace AriaHR.Modules.Attendance.Application.Repositories;

public interface ICenterSmsPolicyRepository
{
    Task<CenterSmsPolicy?> GetByCenterAsync(Guid organizationId, Guid centerId, CancellationToken cancellationToken = default);
    Task AddAsync(CenterSmsPolicy policy, CancellationToken cancellationToken = default);
    void Update(CenterSmsPolicy policy);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}