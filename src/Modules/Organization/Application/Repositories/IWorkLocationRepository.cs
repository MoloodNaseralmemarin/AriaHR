using AriaHR.Modules.Organization.Domain.Entities;
using AriaHR.Shared.Enums;

namespace AriaHR.Modules.Organization.Application.Repositories;

public interface IWorkLocationRepository
{
    Task AddAsync(WorkLocation workLocation, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
    Task<bool> OrganizationExistsAsync(Guid organizationId, CancellationToken cancellationToken = default);

    Task<AttendanceMethod?> GetOrganizationAttendanceMethodAsync(Guid organizationId, CancellationToken cancellationToken = default);

    Task<WorkLocation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<WorkLocation?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<WorkLocation>> GetByOrganizationIdAsync(Guid organizationId, CancellationToken cancellationToken = default);

    void Update(WorkLocation workLocation);
}
