namespace AriaHR.Modules.Reporting.Application.Common;

/// <summary>
/// Standard envelope returned by reporting endpoints.
/// </summary>
public sealed record ReportResponse<T>(
    T Data,
    DateTime GeneratedAtUtc,
    string TimeZone);
