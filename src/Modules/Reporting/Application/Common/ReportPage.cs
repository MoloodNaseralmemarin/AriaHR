namespace AriaHR.Modules.Reporting.Application.Common;

/// <summary>
/// Standard paginated payload returned inside a <see cref="ReportResponse{T}"/>.
/// </summary>
public sealed record ReportPage<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount)
{
    public int TotalPages =>
        TotalCount == 0 || PageSize <= 0
            ? 0
            : (int)Math.Ceiling(TotalCount / (double)PageSize);
}
