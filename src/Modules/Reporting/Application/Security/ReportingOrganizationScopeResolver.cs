using AriaHR.Shared.Services;

namespace AriaHR.Modules.Reporting.Application.Security;

/// <summary>
/// Raised when the current user is not allowed to access the requested reporting scope.
/// </summary>
public sealed class ReportingAccessDeniedException : Exception
{
    public ReportingAccessDeniedException(string message)
        : base(message)
    {
    }
}

/// <summary>
/// Resolves the organization scope for reporting queries from the current user.
/// The organization id supplied by the client is never trusted directly for non-admin roles.
/// </summary>
public sealed class ReportingOrganizationScopeResolver
{
    private readonly ICurrentUserService _currentUserService;

    public ReportingOrganizationScopeResolver(ICurrentUserService currentUserService)
    {
        _currentUserService = currentUserService
            ?? throw new ArgumentNullException(nameof(currentUserService));
    }

    /// <summary>
    /// Returns the organization id to filter by, or null for all organizations.
    /// </summary>
    public Guid? ResolveOrganizationFilter(Guid? requestedOrganizationId)
    {
        if (_currentUserService.IsInRole("SystemAdmin"))
        {
            if (requestedOrganizationId.HasValue && requestedOrganizationId.Value != Guid.Empty)
            {
                return requestedOrganizationId.Value;
            }

            return null;
        }

        var userOrganizationId = _currentUserService.OrganizationId;

        if (!userOrganizationId.HasValue || userOrganizationId.Value == Guid.Empty)
        {
            throw new ReportingAccessDeniedException("شناسه سازمان کاربر مشخص نیست.");
        }

        if (requestedOrganizationId.HasValue
            && requestedOrganizationId.Value != Guid.Empty
            && requestedOrganizationId.Value != userOrganizationId.Value)
        {
            throw new ReportingAccessDeniedException("دسترسی به گزارش سایر سازمان‌ها مجاز نیست.");
        }

        return userOrganizationId.Value;
    }
}
