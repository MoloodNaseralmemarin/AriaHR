namespace AriaHR.Shared.Services;

using AriaHR.Shared.Enums;

public interface IOrganizationLookupService
{
    Task<string?> GetOrganizationNameByIdAsync(Guid organizationId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the attendance authentication method configured for the center.
    /// The lookup is fail-closed: an unknown, deleted or misconfigured center returns
    /// <see cref="AttendanceMethod.GpsAndQr"/> because both authentication factors are required there.
    /// </summary>
    Task<AttendanceMethod> GetAttendanceMethodAsync(Guid organizationId, CancellationToken cancellationToken = default);
}
