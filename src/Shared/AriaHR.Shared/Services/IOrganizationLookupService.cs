namespace AriaHR.Shared.Services;

using AriaHR.Shared.Enums;

public interface IOrganizationLookupService
{
    Task<string?> GetOrganizationNameByIdAsync(Guid organizationId, CancellationToken cancellationToken = default);

    Task<AttendanceMethod> GetAttendanceMethodAsync(Guid organizationId, CancellationToken cancellationToken = default);
}
