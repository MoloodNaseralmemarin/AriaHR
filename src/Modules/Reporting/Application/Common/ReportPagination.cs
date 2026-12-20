namespace AriaHR.Modules.Reporting.Application.Common;

/// <summary>
/// Common paging defaults and validation for reporting endpoints.
/// </summary>
public static class ReportPagination
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    public static (int Page, int PageSize) Normalize(int? page, int? pageSize)
    {
        var resolvedPage = page ?? DefaultPage;
        var resolvedPageSize = pageSize ?? DefaultPageSize;

        if (resolvedPage < 1)
        {
            throw new ArgumentException("شماره صفحه باید حداقل 1 باشد.", nameof(page));
        }

        if (resolvedPageSize < 1)
        {
            throw new ArgumentException("تعداد سطر در صفحه باید حداقل 1 باشد.", nameof(pageSize));
        }

        if (resolvedPageSize > MaxPageSize)
        {
            throw new ArgumentException(
                $"تعداد سطر در صفحه نباید بیشتر از {MaxPageSize} باشد.",
                nameof(pageSize));
        }

        return (resolvedPage, resolvedPageSize);
    }
}
