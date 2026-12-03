using AriaHR.Modules.Organization.Application.Repositories;
using AriaHR.Shared.Enums;

namespace AriaHR.Modules.Organization.Application.Validators;

/// <summary>
/// Validates the center-level attendance authentication method.
/// Only GPS_ONLY and GPS_AND_QR are supported. The rule is enforced in both directions: activating
/// GPS_AND_QR requires at least one active work location of that center whose QR code is enabled and
/// already generated, and removing the last such work location (by disabling its QR code or by
/// deactivating the location) is refused while the center still requires GPS_AND_QR.
/// </summary>
public static class AttendanceMethodInputValidator
{
    public static AttendanceMethod Validate(AttendanceMethod attendanceMethod)
    {
        if (!Enum.IsDefined(typeof(AttendanceMethod), attendanceMethod))
        {
            throw new ArgumentException(
                "روش احراز هویت حضور معتبر نیست. فقط GPS Only یا GPS + QR Code مجاز است.");
        }

        return attendanceMethod;
    }

    /// <summary>
    /// Applies the switch rule shared by every update path: moving a center to GPS_AND_QR requires a
    /// usable QR code, while keeping GPS_AND_QR or moving to GPS_ONLY needs no check.
    /// </summary>
    public static async Task EnsureMethodChangeAllowedAsync(
        Guid organizationId,
        AttendanceMethod currentMethod,
        AttendanceMethod targetMethod,
        IWorkLocationRepository workLocationRepository,
        CancellationToken cancellationToken = default)
    {
        if (targetMethod != AttendanceMethod.GpsAndQr || currentMethod == AttendanceMethod.GpsAndQr)
        {
            return;
        }

        var workLocations = await workLocationRepository.GetByOrganizationIdAsync(organizationId, cancellationToken);

        bool hasEnabledQrCode = workLocations.Any(workLocation =>
            !workLocation.IsDeleted &&
            workLocation.IsActive &&
            workLocation.QrCodeEnabled &&
            !string.IsNullOrWhiteSpace(workLocation.QrCodeIdentifier));

        if (!hasEnabledQrCode)
        {
            throw new ArgumentException(
                "پیکربندی کد کیوآر این مرکز کامل نیست. برای فعال‌سازی احراز هویت GPS + QR Code، ابتدا باید کد کیوآر دست‌کم یکی از محل‌های کار فعال مرکز تولید و فعال شود.");
        }
    }

    /// <summary>
    /// Applies the reciprocal switch rule when a work location stops being a usable QR code: disabling
    /// its QR code or deactivating the location is refused when it is the last usable QR code of a center
    /// that currently requires GPS_AND_QR. Leaving the center in that state would demand a QR code that
    /// no longer exists and would block every employee of the center, so the manager must first move the
    /// center to GPS_ONLY (which this rule deliberately allows).
    /// The check is a read-then-write guard; concurrent removals in the same center are not serialized.
    /// </summary>
    public static async Task EnsureQrRemovalAllowedAsync(
        Guid organizationId,
        Guid workLocationId,
        IWorkLocationRepository workLocationRepository,
        CancellationToken cancellationToken = default)
    {
        if (workLocationRepository == null)
        {
            throw new ArgumentNullException(nameof(workLocationRepository));
        }

        if (organizationId == Guid.Empty || workLocationId == Guid.Empty)
        {
            return;
        }

        var method = await workLocationRepository.GetOrganizationAttendanceMethodAsync(organizationId, cancellationToken);
        if (method != AttendanceMethod.GpsAndQr)
        {
            return;
        }

        var workLocations = await workLocationRepository.GetByOrganizationIdAsync(organizationId, cancellationToken);

        bool hasAnotherUsableQrCode = workLocations.Any(workLocation =>
            workLocation.Id != workLocationId &&
            !workLocation.IsDeleted &&
            workLocation.IsActive &&
            workLocation.QrCodeEnabled &&
            !string.IsNullOrWhiteSpace(workLocation.QrCodeIdentifier));

        if (!hasAnotherUsableQrCode)
        {
            throw new ArgumentException(
                "این آخرین محل کار دارای کد کیوآر فعال این مرکز است. برای غیرفعال کردن کد کیوآر یا غیرفعال کردن این محل کار، ابتدا روش احراز هویت مرکز را به «فقط GPS» تغییر دهید.");
        }
    }
}
