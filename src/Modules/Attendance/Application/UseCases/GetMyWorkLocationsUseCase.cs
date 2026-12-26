using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.Options;
using AriaHR.Shared.Enums;
using AriaHR.Shared.Services;
using Microsoft.Extensions.Options;

namespace AriaHR.Modules.Attendance.Application.UseCases;

/// <summary>
/// Returns the active work locations the signed-in employee may choose as an attendance site.
/// Authorization uses the employee's own center from the database, never a value from the request, and only
/// locations whose verification mode is supported are returned: a location with an invalid configuration must
/// never be offered, because the attendance endpoints would reject it.
/// </summary>
public class GetMyWorkLocationsUseCase : IGetMyWorkLocationsUseCase
{
    private readonly ICurrentUserService _currentUserService;
    private readonly IEmployeeLookupService _employeeLookupService;
    private readonly IWorkLocationLookupService _workLocationLookupService;
    private readonly GpsValidationOptions _gpsOptions;

    public GetMyWorkLocationsUseCase(
        ICurrentUserService currentUserService,
        IEmployeeLookupService employeeLookupService,
        IWorkLocationLookupService workLocationLookupService,
        IOptions<GpsValidationOptions>? gpsOptions = null)
    {
        _currentUserService = currentUserService ?? throw new ArgumentNullException(nameof(currentUserService));
        _employeeLookupService = employeeLookupService ?? throw new ArgumentNullException(nameof(employeeLookupService));
        _workLocationLookupService = workLocationLookupService ?? throw new ArgumentNullException(nameof(workLocationLookupService));
        _gpsOptions = gpsOptions?.Value ?? new GpsValidationOptions();
    }

    public async Task<IReadOnlyList<AvailableWorkLocationDto>> ExecuteAsync(CancellationToken cancellationToken = default)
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

        return workLocations
            .Where(location =>
                location.OrganizationId == organizationId &&
                location.IsActive &&
                AttendanceVerificationModes.IsSupported(location.VerificationMode))
            .Select(location => new AvailableWorkLocationDto
            {
                WorkLocationId = location.Id,
                Name = location.Name,
                Address = null,
                Latitude = location.Latitude,
                Longitude = location.Longitude,
                AllowedRadiusInMeters = location.AllowedRadiusInMeters,
                MaxGpsAccuracyInMeters = _gpsOptions.MaxGpsAccuracyInMeters,
                AttendanceVerificationMode = AttendanceVerificationModes.ToApiName(location.VerificationMode),
                GpsRequired = true,
                QrCodeRequired = location.VerificationMode == AttendanceMethod.GpsAndQr,
                QrCodeEnabled = location.QrCodeEnabled,
                QrRotationIntervalMinutes = location.QrRotationIntervalMinutes
            })
            .ToList();
    }
}
