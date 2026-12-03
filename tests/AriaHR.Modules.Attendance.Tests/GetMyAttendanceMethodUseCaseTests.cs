using AriaHR.Modules.Attendance.Application.UseCases;
using AriaHR.Shared.Enums;
using AriaHR.Shared.Services;
using Xunit;

namespace AriaHR.Modules.Attendance.Tests;

public class GetMyAttendanceMethodUseCaseTests
{
    private sealed class FakeCurrentUser : ICurrentUserService
    {
        public Guid UserId { get; set; } = Guid.NewGuid();
        public Guid? OrganizationId { get; set; } = Guid.NewGuid();
        public IReadOnlyList<string> Roles { get; set; } = new List<string> { "Employee" };
        public bool IsInRole(string role) => Roles.Contains(role);
        public Guid ResolveOrganizationId(Guid? requestOrgId = null) => OrganizationId ?? Guid.Empty;
    }

    private sealed class FakeEmployeeLookup : IEmployeeLookupService
    {
        public Guid? EmployeeId { get; set; } = Guid.NewGuid();
        public Guid OrganizationId { get; set; } = Guid.NewGuid();

        public Task<(Guid EmployeeId, Guid OrganizationId)?> GetEmployeeDetailsByUserIdAsync(
            Guid userId,
            CancellationToken cancellationToken = default)
            => Task.FromResult<(Guid EmployeeId, Guid OrganizationId)?>(
                EmployeeId.HasValue ? (EmployeeId.Value, OrganizationId) : null);

        public Task<IReadOnlyDictionary<Guid, (string FirstName, string LastName, string FullName)>> GetEmployeeNamesByIdsAsync(
            IEnumerable<Guid> employeeIds,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyDictionary<Guid, (string FirstName, string LastName, string FullName)>>(
                new Dictionary<Guid, (string FirstName, string LastName, string FullName)>());
    }

    private sealed class FakeOrganizationLookup : IOrganizationLookupService
    {
        public AttendanceMethod Method { get; set; } = AttendanceMethod.GpsAndQr;
        public Guid? RequestedOrganizationId { get; private set; }

        public Task<string?> GetOrganizationNameByIdAsync(Guid organizationId, CancellationToken cancellationToken = default)
            => Task.FromResult<string?>("مرکز تست");

        public Task<AttendanceMethod> GetAttendanceMethodAsync(Guid organizationId, CancellationToken cancellationToken = default)
        {
            RequestedOrganizationId = organizationId;
            return Task.FromResult(Method);
        }
    }

    private static (GetMyAttendanceMethodUseCase UseCase, FakeCurrentUser User, FakeEmployeeLookup Employee, FakeOrganizationLookup Organization) CreateUseCase()
    {
        var user = new FakeCurrentUser();
        var employee = new FakeEmployeeLookup();
        var organization = new FakeOrganizationLookup();
        return (new GetMyAttendanceMethodUseCase(user, employee, organization), user, employee, organization);
    }

    [Fact]
    public async Task ResolvesTheMethodOfTheEmployeesOwnCenter()
    {
        var (useCase, _, employee, organization) = CreateUseCase();
        organization.Method = AttendanceMethod.GpsOnly;

        var method = await useCase.ExecuteAsync();

        Assert.Equal(AttendanceMethod.GpsOnly, method);
        Assert.Equal(employee.OrganizationId, organization.RequestedOrganizationId);
    }

    [Fact]
    public async Task ReturnsTheLookupsFailClosedValueForAnUnknownCenter()
    {
        var (useCase, _, _, organization) = CreateUseCase();
        organization.Method = AttendanceMethod.GpsAndQr;

        var method = await useCase.ExecuteAsync();

        Assert.Equal(AttendanceMethod.GpsAndQr, method);
    }

    [Fact]
    public async Task RejectsAnUnauthenticatedUser()
    {
        var (useCase, user, _, _) = CreateUseCase();
        user.UserId = Guid.Empty;

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => useCase.ExecuteAsync());
    }

    [Fact]
    public async Task RejectsAUserWithoutEmployeeProfile()
    {
        var (useCase, _, employee, _) = CreateUseCase();
        employee.EmployeeId = null;

        await Assert.ThrowsAsync<InvalidOperationException>(() => useCase.ExecuteAsync());
    }
}
