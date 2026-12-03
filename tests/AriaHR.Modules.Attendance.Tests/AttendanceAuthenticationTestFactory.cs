using AriaHR.Modules.Attendance.Application.Authentication;
using AriaHR.Modules.Attendance.Application.Options;
using AriaHR.Shared.Enums;
using AriaHR.Shared.Services;
using Microsoft.Extensions.Options;

namespace AriaHR.Modules.Attendance.Tests;

/// <summary>
/// Organization lookup double whose attendance method can be changed per test.
/// </summary>
internal sealed class FakeOrganizationLookupService : IOrganizationLookupService
{
    public FakeOrganizationLookupService(AttendanceMethod attendanceMethod = AttendanceMethod.GpsAndQr)
    {
        AttendanceMethod = attendanceMethod;
    }

    public AttendanceMethod AttendanceMethod { get; set; }

    /// <summary>
    /// When set, every other organization id is treated as unknown and must fail closed.
    /// </summary>
    public Guid? KnownOrganizationId { get; set; }

    public Task<string?> GetOrganizationNameByIdAsync(Guid organizationId, CancellationToken cancellationToken = default)
    {
        return Task.FromResult<string?>("مرکز تست");
    }

    public Task<AttendanceMethod> GetAttendanceMethodAsync(Guid organizationId, CancellationToken cancellationToken = default)
    {
        if (KnownOrganizationId.HasValue && KnownOrganizationId.Value != organizationId)
        {
            return Task.FromResult(AttendanceMethod.GpsAndQr);
        }

        return Task.FromResult(AttendanceMethod);
    }
}

internal static class AttendanceAuthenticationTestFactory
{
    public static IAttendanceAuthenticationService Create(
        IWorkLocationLookupService workLocationLookupService,
        AttendanceMethod attendanceMethod = AttendanceMethod.GpsAndQr,
        GpsValidationOptions? gpsValidationOptions = null)
        => Create(workLocationLookupService, new FakeOrganizationLookupService(attendanceMethod), gpsValidationOptions);

    public static IAttendanceAuthenticationService Create(
        IWorkLocationLookupService workLocationLookupService,
        FakeOrganizationLookupService organizationLookupService,
        GpsValidationOptions? gpsValidationOptions = null)
    {
        return new AttendanceAuthenticationService(
            organizationLookupService,
            workLocationLookupService,
            new GpsReadingValidator(Options.Create(gpsValidationOptions ?? new GpsValidationOptions())));
    }
}
