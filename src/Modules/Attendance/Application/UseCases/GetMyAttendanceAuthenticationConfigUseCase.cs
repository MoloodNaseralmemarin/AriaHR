using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.Options;
using AriaHR.Shared.Enums;
using AriaHR.Shared.Services;
using Microsoft.Extensions.Options;

namespace AriaHR.Modules.Attendance.Application.UseCases;

/// <summary>
/// Resolves the attendance verification mode of the signed-in employee's work locations so the employee page can
/// render exactly the required authentication steps. This is a read model only; the attendance endpoints
/// re-resolve each work location's mode from the database and enforce it themselves.
/// </summary>
public class GetMyAttendanceAuthenticationConfigUseCase : IGetMyAttendanceAuthenticationConfigUseCase
{
    private readonly ICurrentUserService _currentUserService;
    private readonly IEmployeeLookupService _employeeLookupService;
    private readonly IOrganizationLookupService _organizationLookupService;
    private readonly IWorkLocationLookupService _workLocationLookupService;
    private readonly GpsValidationOptions _gpsOptions;

    public GetMyAttendanceAuthenticationConfigUseCase(
        ICurrentUserService currentUserService,
        IEmployeeLookupService employeeLookupService,
        IOrganizationLookupService organizationLookupService,
        IWorkLocationLookupService workLocationLookupService,
        IOptions<GpsValidationOptions> gpsOptions)
    {
        _currentUserService = currentUserService ?? throw new ArgumentNullException(nameof(currentUserService));
        _employeeLookupService = employeeLookupService ?? throw new ArgumentNullException(nameof(employeeLookupService));
        _organizationLookupService = organizationLookupService ?? throw new ArgumentNullException(nameof(organizationLookupService));
        _workLocationLookupService = workLocationLookupService ?? throw new ArgumentNullException(nameof(workLocationLookupService));
        _gpsOptions = gpsOptions?.Value ?? new GpsValidationOptions();
    }

    public async Task<AttendanceAuthenticationConfigDto> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        Guid userId = _currentUserService.UserId;
        if (userId == Guid.Empty)
        {
            throw new UnauthorizedAccessException("کاربر احراز هویت نشده است.");
        }

        var employeeDetails = await _employeeLookupService.GetEmployeeDetailsByUserIdAsync(userId, cancellationToken);
        if (!employeeDetails.HasValue)
        {
            throw new InvalidOperationException("اطلاعات کارمندی برای کاربر جاری یافت نشد.");
        }

        Guid organizationId = employeeDetails.Value.OrganizationId;

        var workLocations = await _workLocationLookupService.GetActiveWorkLocationsForOrganizationAsync(
            organizationId,
            cancellationToken);

        var primaryLocation = workLocations.FirstOrDefault();

        // Each work location owns its mode. Only when the center has no active location does the center-level
        // setting remain the display fallback (attendance itself would then fail with WORK_LOCATION_NOT_FOUND).
        AttendanceMethod mode = primaryLocation?.VerificationMode
            ?? await _organizationLookupService.GetAttendanceMethodAsync(organizationId, cancellationToken);

        if (!AttendanceVerificationModes.IsSupported(mode))
        {
            throw new InvalidOperationException("روش احراز هویت حضور برای مرکز شما پیکربندی نشده است.");
        }

        return new AttendanceAuthenticationConfigDto
        {
            OrganizationId = organizationId,
            AttendanceMethod = mode,
            AttendanceVerificationMode = AttendanceVerificationModes.ToApiName(mode),
            GpsRequired = true,
            QrCodeRequired = mode == AttendanceMethod.GpsAndQr,
            WorkLocationId = primaryLocation?.Id,
            WorkLocationName = primaryLocation?.Name,
            Latitude = primaryLocation?.Latitude,
            Longitude = primaryLocation?.Longitude,
            AllowedRadiusInMeters = primaryLocation?.AllowedRadiusInMeters,
            MaxGpsAccuracyInMeters = _gpsOptions.MaxGpsAccuracyInMeters,
            WorkLocations = workLocations
                .Select(location => new WorkLocationVerificationConfigDto
                {
                    WorkLocationId = location.Id,
                    Name = location.Name,
                    Latitude = location.Latitude,
                    Longitude = location.Longitude,
                    AllowedRadiusInMeters = location.AllowedRadiusInMeters,
                    AttendanceVerificationMode = AttendanceVerificationModes.ToApiName(location.VerificationMode),
                    GpsRequired = true,
                    QrCodeRequired = location.VerificationMode == AttendanceMethod.GpsAndQr
                })
                .ToList()
        };
    }
}
