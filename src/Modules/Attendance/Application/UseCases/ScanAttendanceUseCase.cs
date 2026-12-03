using AriaHR.Modules.Attendance.Application.Authentication;
using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.Exceptions;
using AriaHR.Modules.Attendance.Application.Geofencing;
using AriaHR.Modules.Attendance.Application.Options;
using AriaHR.Modules.Attendance.Application.Repositories;
using AriaHR.Modules.Attendance.Application.Shifts;
using AriaHR.Modules.Attendance.Domain.Entities;
using AriaHR.Shared.Enums;
using AriaHR.Shared.Services;
using AriaHR.Shared.Utils;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AriaHR.Modules.Attendance.Application.UseCases;

/// <summary>
/// QR + GPS attendance scan.
/// The employee identity and the center's attendance method are resolved on the server, and every
/// authentication decision is made by the shared attendance authentication gate.
/// </summary>
public class ScanAttendanceUseCase : IScanAttendanceUseCase
{
    private const string CheckInAction = "CheckIn";
    private const string CheckOutAction = "CheckOut";

    private readonly IAttendanceRecordRepository _repository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IEmployeeLookupService _employeeLookupService;
    private readonly IAttendanceAuthenticationService _authenticationService;
    private readonly AttendancePolicyOptions _policyOptions;
    private readonly IShiftLookupService? _shiftLookupService;
    private readonly ILeaveLookupService? _leaveLookupService;
    private readonly ILogger<ScanAttendanceUseCase>? _logger;

    public ScanAttendanceUseCase(
        IAttendanceRecordRepository repository,
        ICurrentUserService currentUserService,
        IEmployeeLookupService employeeLookupService,
        IAttendanceAuthenticationService authenticationService,
        IOptions<AttendancePolicyOptions> policyOptions,
        IShiftLookupService? shiftLookupService = null,
        ILeaveLookupService? leaveLookupService = null,
        ILogger<ScanAttendanceUseCase>? logger = null)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _currentUserService = currentUserService ?? throw new ArgumentNullException(nameof(currentUserService));
        _employeeLookupService = employeeLookupService ?? throw new ArgumentNullException(nameof(employeeLookupService));
        _authenticationService = authenticationService ?? throw new ArgumentNullException(nameof(authenticationService));
        _policyOptions = policyOptions?.Value ?? new AttendancePolicyOptions();
        _shiftLookupService = shiftLookupService;
        _leaveLookupService = leaveLookupService;
        _logger = logger;
    }

    public async Task<AttendanceScanResponse> ExecuteAsync(
        ScanAttendanceRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request == null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        Guid userId = _currentUserService.UserId;
        if (userId == Guid.Empty)
        {
            throw new UnauthorizedAccessException("کاربر احراز هویت نشده است.");
        }

        var employeeDetails = await _employeeLookupService.GetEmployeeDetailsByUserIdAsync(userId, cancellationToken);
        if (!employeeDetails.HasValue)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.EmployeeNotFound,
                "اطلاعات کارمندی برای کاربر جاری یافت نشد.",
                403);
        }

        var (employeeId, organizationId) = employeeDetails.Value;

        DateTime nowUtc = DateTime.UtcNow;

        string? idempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey)
            ? null
            : request.IdempotencyKey.Trim();

        if (idempotencyKey != null && idempotencyKey.Length > 100)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.InvalidRequest,
                "شناسه یکتای درخواست نمی‌تواند بیش از ۱۰۰ کاراکتر باشد.",
                400);
        }

        if (idempotencyKey != null)
        {
            var replayed = await _repository.GetByEmployeeAndIdempotencyKeyAsync(employeeId, idempotencyKey, cancellationToken);
            if (replayed != null)
            {
                bool isCheckOutReplay = string.Equals(replayed.CheckOutIdempotencyKey, idempotencyKey, StringComparison.Ordinal);
                return await BuildReplayResponseAsync(replayed, isCheckOutReplay ? CheckOutAction : CheckInAction, cancellationToken);
            }
        }

        if (request.DeviceInfo != null && request.DeviceInfo.Length > 500)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.InvalidRequest,
                "اطلاعات دستگاه نمی‌تواند بیشتر از ۵۰۰ کاراکتر باشد.",
                400);
        }

        if (request.Notes != null && request.Notes.Length > 1000)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.InvalidRequest,
                "توضیحات نمی‌تواند بیشتر از ۱۰۰۰ کاراکتر باشد.",
                400);
        }

        // Method, QR authenticity and the GPS gate are all decided server-side. The scan endpoint is
        // inherently a QR attempt, so it is rejected outright in a GPS_ONLY center.
        var authentication = await _authenticationService.AuthenticateAsync(
            new AttendanceAuthenticationInput(
                organizationId,
                request.Latitude,
                request.Longitude,
                request.GpsAccuracyInMeters,
                request.LocationTimestampUtc,
                WorkLocationId: null,
                request.QRCodeToken,
                nowUtc,
                RequireLocationTimestamp: true),
            cancellationToken);

        var workLocation = authentication.WorkLocation;
        var gps = authentication.Gps;
        var geofence = authentication.Geofence;
        double distanceMeters = authentication.DistanceInMeters;

        var activeRecord = await _repository.GetActiveCheckInByEmployeeIdAsync(employeeId, cancellationToken);
        string attendanceAction = ResolveAction(request.AttendanceAction, activeRecord != null);

        if (attendanceAction == CheckInAction && activeRecord != null)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.DuplicateAttendance,
                "برای امروز ورود فعال ثبت شده است. ابتدا خروج ثبت کنید.",
                409);
        }

        if (attendanceAction == CheckOutAction && activeRecord == null)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.InvalidAttendanceAction,
                "تردد ورودی فعالی برای ثبت خروج یافت نشد.",
                400);
        }

        if (_leaveLookupService != null &&
            await _leaveLookupService.IsEmployeeOnApprovedLeaveAsync(employeeId, nowUtc, cancellationToken))
        {
            throw new LeaveRestrictionException();
        }

        // Shift assignment and working window.
        var shiftEvaluation = await ValidateShiftAsync(employeeId, attendanceAction, nowUtc, cancellationToken);

        // Persist only after every validation passed.
        if (attendanceAction == CheckInAction)
        {
            var record = new AttendanceRecord
            {
                Id = Guid.NewGuid(),
                OrganizationId = organizationId,
                EmployeeId = employeeId,
                CheckInTime = nowUtc,
                CheckInLatitude = gps.Latitude,
                CheckInLongitude = gps.Longitude,
                CheckInAccuracy = gps.AccuracyInMeters,
                CheckInDistanceInMeters = distanceMeters,
                CheckInLocationTimestampUtc = gps.LocationTimestampUtc,
                CheckInIdempotencyKey = idempotencyKey,
                WorkLocationId = workLocation.Id,
                QRCodeId = authentication.QrCodeId,
                Method = authentication.Method == AttendanceMethod.GpsOnly ? "GPS" : "QRCode",
                Status = "Present",
                IsWithinGeofence = true,
                DeviceInfo = request.DeviceInfo,
                Notes = request.Notes,
                CreatedAtUtc = nowUtc
            };

            await _repository.AddAsync(record, cancellationToken);
            await _repository.SaveChangesAsync(cancellationToken);

            return AttendanceScanResponse.Ok(
                AttendanceErrorCodes.AttendanceRegistered,
                "حضور شما با موفقیت ثبت شد",
                BuildData(record, workLocation, CheckInAction, distanceMeters, shiftEvaluation.IsLate, shiftEvaluation.IsEarlyDeparture, isReplay: false, shiftName: shiftEvaluation.ShiftName, geofence: geofence, gpsAccuracy: gps.AccuracyInMeters));
        }

        var active = activeRecord!;
        active.CheckOutTime = nowUtc;
        active.CheckOutLatitude = gps.Latitude;
        active.CheckOutLongitude = gps.Longitude;
        active.CheckOutAccuracy = gps.AccuracyInMeters;
        active.CheckOutDistanceInMeters = distanceMeters;
        active.CheckOutLocationTimestampUtc = gps.LocationTimestampUtc;
        active.CheckOutIdempotencyKey = idempotencyKey;
        active.WorkLocationId ??= workLocation.Id;

        if (!string.IsNullOrWhiteSpace(request.DeviceInfo))
        {
            active.DeviceInfo = string.IsNullOrWhiteSpace(active.DeviceInfo)
                ? request.DeviceInfo
                : $"{active.DeviceInfo} | Checkout: {request.DeviceInfo}";
        }

        if (!string.IsNullOrWhiteSpace(request.Notes))
        {
            active.Notes = string.IsNullOrWhiteSpace(active.Notes)
                ? request.Notes
                : $"{active.Notes}\nCheckout Note: {request.Notes}";
        }

        if (active.Status != "Approved")
        {
            active.Status = "Completed";
        }

        active.UpdatedAtUtc = nowUtc;

        await _repository.UpdateAsync(active, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);

        return AttendanceScanResponse.Ok(
            AttendanceErrorCodes.AttendanceRegistered,
            "خروج شما با موفقیت ثبت شد",
            BuildData(active, workLocation, CheckOutAction, distanceMeters, isLate: false, isEarlyDeparture: shiftEvaluation.IsEarlyDeparture, isReplay: false, shiftName: shiftEvaluation.ShiftName, geofence: geofence, gpsAccuracy: gps.AccuracyInMeters));
    }

    private async Task<ShiftEvaluation> ValidateShiftAsync(
        Guid employeeId,
        string attendanceAction,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        if (!_policyOptions.ShiftValidationEnabled || _shiftLookupService == null)
        {
            return new ShiftEvaluation(false, false, null);
        }

        var (localDate, localTime) = TimezoneHelper.GetIranLocalComponents(nowUtc);
        var assignment = await _shiftLookupService.GetShiftAssignmentForEmployeeOnDateAsync(
            employeeId,
            localDate,
            cancellationToken);

        if (assignment == null)
        {
            // Employees without an assignment are not blocked; existing attendance behaviour is preserved.
            return new ShiftEvaluation(false, false, null);
        }

        if (!assignment.IsShiftActive)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.ShiftValidationFailed,
                $"شیفت «{assignment.ShiftName}» غیرفعال است.",
                400);
        }

        try
        {
            var evaluation = attendanceAction == CheckInAction
                ? ShiftTimeValidator.ValidateCheckIn(assignment, localTime, _policyOptions)
                : ShiftTimeValidator.ValidateCheckOut(assignment, localTime, _policyOptions);

            return new ShiftEvaluation(evaluation.IsLate, evaluation.IsEarlyDeparture, assignment.ShiftName);
        }
        catch (InvalidOperationException ex)
        {
            throw new AttendanceScanException(
                AttendanceErrorCodes.ShiftValidationFailed,
                ex.Message,
                400);
        }
    }

    private async Task<AttendanceScanResponse> BuildReplayResponseAsync(
        AttendanceRecord record,
        string action,
        CancellationToken cancellationToken)
    {
        WorkLocationDetailsDto? workLocation = null;
        if (record.WorkLocationId.HasValue)
        {
            workLocation = await _authenticationService.GetWorkLocationAsync(record.WorkLocationId.Value, cancellationToken);
        }

        var data = new AttendanceScanData
        {
            AttendanceId = record.Id,
            WorkLocationId = record.WorkLocationId,
            WorkLocationName = workLocation?.Name,
            AttendanceAction = action,
            DistanceInMeters = AttendanceScanDataFactory.ToMeters(
                action == CheckInAction ? record.CheckInDistanceInMeters : record.CheckOutDistanceInMeters),
            AllowedRadiusInMeters = workLocation?.AllowedRadiusInMeters,
            RegisteredAtUtc = action == CheckInAction ? record.CheckInTime : record.CheckOutTime,
            AttendanceStatus = record.Status,
            IsReplay = true
        };

        return AttendanceScanResponse.Ok(
            AttendanceErrorCodes.AttendanceRegistered,
            "این درخواست قبلاً ثبت شده است و مجدداً ثبت نشد.",
            data);
    }

    private static AttendanceScanData BuildData(
        AttendanceRecord record,
        WorkLocationDetailsDto workLocation,
        string action,
        double distanceMeters,
        bool isLate,
        bool isEarlyDeparture,
        bool isReplay,
        string? shiftName,
        GeofenceEvaluation? geofence = null,
        double? gpsAccuracy = null)
    {
        return new AttendanceScanData
        {
            AttendanceId = record.Id,
            WorkLocationId = workLocation.Id,
            WorkLocationName = workLocation.Name,
            AttendanceAction = action,
            DistanceInMeters = AttendanceScanDataFactory.ToMeters(distanceMeters),
            AllowedRadiusInMeters = workLocation.AllowedRadiusInMeters,
            GpsAccuracyInMeters = gpsAccuracy,
            EffectiveDistanceMeters = AttendanceScanDataFactory.ToMeters(geofence?.EffectiveDistanceInMeters),
            UncertaintyCreditMeters = geofence?.UncertaintyCreditMeters,
            GeofenceOutcome = geofence?.Outcome.ToString(),
            RegisteredAtUtc = action == CheckInAction ? record.CheckInTime : record.CheckOutTime,
            AttendanceStatus = record.Status,
            IsLate = isLate,
            IsEarlyDeparture = isEarlyDeparture,
            ShiftName = shiftName,
            IsReplay = isReplay
        };
    }

    private static string ResolveAction(string? requestedAction, bool hasActiveCheckIn)
    {
        if (string.IsNullOrWhiteSpace(requestedAction))
        {
            return hasActiveCheckIn ? CheckOutAction : CheckInAction;
        }

        string normalized = requestedAction.Trim();
        if (string.Equals(normalized, CheckInAction, StringComparison.OrdinalIgnoreCase))
        {
            return CheckInAction;
        }

        if (string.Equals(normalized, CheckOutAction, StringComparison.OrdinalIgnoreCase))
        {
            return CheckOutAction;
        }

        throw new AttendanceScanException(
            AttendanceErrorCodes.InvalidAttendanceAction,
            "نوع عملیات تردد باید CheckIn یا CheckOut باشد.",
            400);
    }

    private readonly record struct ShiftEvaluation(bool IsLate, bool IsEarlyDeparture, string? ShiftName);
}
