using System.Security.Claims;
using AriaHR.Modules.Reporting.Application.Common;
using AriaHR.Modules.Reporting.Application.Security;
using AriaHR.Modules.Reporting.Application.UseCases.GetEmployeeDirectory;
using AriaHR.Modules.Reporting.Application.UseCases.GetEmployeeHeadcount;
using AriaHR.Modules.Reporting.Infrastructure;
using AriaHR.Shared.Contracts.Reporting;
using AriaHR.Shared.Services;
using AriaHR.Shared.Utils;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace AriaHR.Modules.Reporting.Tests;

public class ReportingFoundationTests
{
    private static CurrentUserService CreateCurrentUser(string role, Guid? organizationId = null)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
            new(ClaimTypes.Role, role)
        };

        if (organizationId.HasValue)
        {
            claims.Add(new Claim("organization_id", organizationId.Value.ToString()));
        }

        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"))
        };

        return new CurrentUserService(new HttpContextAccessor { HttpContext = httpContext });
    }

    [Fact]
    public void Pagination_WithoutValues_ReturnsDefaults()
    {
        var (page, pageSize) = ReportPagination.Normalize(null, null);

        Assert.Equal(1, page);
        Assert.Equal(20, pageSize);
    }

    [Fact]
    public void Pagination_WithValidValues_ReturnsThem()
    {
        var (page, pageSize) = ReportPagination.Normalize(3, 100);

        Assert.Equal(3, page);
        Assert.Equal(100, pageSize);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(-1, 20)]
    [InlineData(1, 0)]
    [InlineData(1, -5)]
    [InlineData(1, 101)]
    public void Pagination_WithInvalidValues_ThrowsArgumentException(int page, int pageSize)
    {
        Assert.Throws<ArgumentException>(() => ReportPagination.Normalize(page, pageSize));
    }

    [Fact]
    public void ReportPage_CalculatesTotalPages()
    {
        var page = new ReportPage<int>(new[] { 1, 2 }, 1, 2, 5);

        Assert.Equal(3, page.TotalPages);
    }

    [Fact]
    public void ReportPage_WithNoItems_HasZeroTotalPages()
    {
        var page = new ReportPage<int>(Array.Empty<int>(), 1, 20, 0);

        Assert.Equal(0, page.TotalPages);
    }

    [Fact]
    public void ScopeResolver_SystemAdminWithoutFilter_ReturnsAllOrganizations()
    {
        var resolver = new ReportingOrganizationScopeResolver(CreateCurrentUser("SystemAdmin"));

        var result = resolver.ResolveOrganizationFilter(null);

        Assert.Null(result);
    }

    [Fact]
    public void ScopeResolver_SystemAdminWithFilter_ReturnsRequestedOrganization()
    {
        var requestedOrganization = Guid.NewGuid();
        var resolver = new ReportingOrganizationScopeResolver(CreateCurrentUser("SystemAdmin"));

        var result = resolver.ResolveOrganizationFilter(requestedOrganization);

        Assert.Equal(requestedOrganization, result);
    }

    [Fact]
    public void ScopeResolver_CenterManagerWithEmptyOrganizationFilter_ReturnsOwnOrganization()
    {
        var ownOrganization = Guid.NewGuid();
        var resolver = new ReportingOrganizationScopeResolver(
            CreateCurrentUser("CenterManager", ownOrganization));

        var result = resolver.ResolveOrganizationFilter(Guid.Empty);

        Assert.Equal(ownOrganization, result);
    }

    [Fact]
    public void ScopeResolver_CenterManagerWithOtherOrganizationFilter_ThrowsAccessDenied()
    {
        var resolver = new ReportingOrganizationScopeResolver(
            CreateCurrentUser("CenterManager", Guid.NewGuid()));

        Assert.Throws<ReportingAccessDeniedException>(
            () => resolver.ResolveOrganizationFilter(Guid.NewGuid()));
    }

    [Fact]
    public void ScopeResolver_CenterManagerWithoutOrganizationClaim_ThrowsAccessDenied()
    {
        var resolver = new ReportingOrganizationScopeResolver(CreateCurrentUser("CenterManager"));

        Assert.Throws<ReportingAccessDeniedException>(
            () => resolver.ResolveOrganizationFilter(null));
    }

    [Fact]
    public void DependencyInjection_ResolvesReportingServices()
    {
        var services = new ServiceCollection();
        services.AddSingleton(Mock.Of<ICurrentUserService>());
        services.AddSingleton(Mock.Of<IEmployeeReportingReadService>());
        services.AddSingleton(Mock.Of<IIdentityUserReportingReadService>());
        services.AddReportingInfrastructure();

        using var provider = services.BuildServiceProvider();

        Assert.NotNull(provider.GetRequiredService<ReportingOrganizationScopeResolver>());
        Assert.NotNull(provider.GetRequiredService<IGetEmployeeHeadcountUseCase>());
        Assert.NotNull(provider.GetRequiredService<IGetEmployeeDirectoryUseCase>());
    }

    [Fact]
    public void TimezoneHelper_IranLocalDayBoundaries_ConvertToUtc()
    {
        var localDate = new DateOnly(2026, 1, 1);

        var startUtc = TimezoneHelper.ConvertIranLocalDateToUtcStart(localDate);
        var endExclusiveUtc = TimezoneHelper.ConvertIranLocalDateToUtcEndExclusive(localDate);

        Assert.Equal(new DateTime(2025, 12, 31, 20, 30, 0, DateTimeKind.Utc), startUtc);
        Assert.Equal(new DateTime(2026, 1, 1, 20, 30, 0, DateTimeKind.Utc), endExclusiveUtc);
    }
}
