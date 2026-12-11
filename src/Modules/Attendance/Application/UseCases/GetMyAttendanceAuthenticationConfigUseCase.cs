using AriaHR.Modules.Attendance.Application.Options;
using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Shared.Enums;
using AriaHR.Shared.Services;
using Microsoft.Extensions.Options;

namespace AriaHR.Modules.Attendance.Application.UseCases;

/// <summary>
/// Resolves the attendance verification mode of the signed-in employee's work locations so the employee page can
/// render exactly the required authentication steps. This is a read model only; the attendance endpoints
/// re-resolve the selected work location's mode from the database and enforce it themselves.
/// The mode is taken from the work locations only. There is no center-level fallback.
/// </summary>
public class GetMyAttendanceAuthenticationConfigUseCase : IGetMyAttendanceAuthenticationConfigUseCase
{
    private readonly ICurrentUserService _currentUserService;
    private readonly IEmployeeLookupService _employeeLookupService;
    private readonly IWorkLocationLookupService _workLocationLookupService;
    private readonly GpsValidationOptions _gpsOptions;

    public GetMyAttendanceAuthenticationConfigUseCase(
        ICurrentUserService currentUserService,
        IEmployeeLookupService employeeLookupService,
        IWorkLocationLookupService workLocationLookupService,
        IOptions<GpsValidationOptions> gpsOptions)
    {
        _currentUserService = currentUserService ?? throw new ArgumentNullException(nameof(currentUserService));
        _employeeLookupService = employeeLookupService ?? throw new ArgumentNullException(nameof(employeeLookupService));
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

        // Every location owns its mode, so the display mode comes from the first active location only as a
        // convenience value. Attendance itself is always authorized against the explicitly selected location.
        var primaryLocation = workLocations.FirstOrDefault();

        if (primaryLocation == null)
        {
            throw new InvalidOperationException("برای مرکز شما هیچ محل کار فعالی ثبت نشده است.");
        }

        AttendanceMethod mode = primaryLocation.VerificationMode;

        if (!AttendanceVerificationModes.IsSupported(mode))
        {
            throw new InvalidOperationException("روش احراز هویت حضور برای محل کارهای مرکز شما پیکربندی نشده است.");
        }

        return new AttendanceAuthenticationConfigDto
        {
            OrganizationId = organizationId,
            AttendanceMethod = mode,
            AttendanceVerificationMode = AttendanceVerificationModes.ToApiName(mode),
            GpsRequired = true,
            QrCodeRequired = mode == AttendanceMethod.GpsAndQr,
            WorkLocationId = primaryLocation.Id,
            WorkLocationName = primaryLocation.Name,
            Latitude = primaryLocation.Latitude,
            Longitude = primaryLocation.Longitude,
            AllowedRadiusInMeters = primaryLocation.AllowedRadiusInMeters,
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
