namespace AriaHR.Shared.Services;

public interface IEmployeeLookupService
{
    Task<(Guid EmployeeId, Guid OrganizationId)?> GetEmployeeDetailsByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyDictionary<Guid, (string FirstName, string LastName, string FullName)>> GetEmployeeNamesByIdsAsync(IEnumerable<Guid> employeeIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Resolves the organization of an employee. Default implementation returns null so existing
    /// implementations keep compiling; Identity overrides it where needed.
    /// </summary>
    Task<Guid?> GetEmployeeOrganizationAsync(Guid employeeId, CancellationToken cancellationToken = default)
        => Task.FromResult<Guid?>(null);

    /// <summary>
    /// Returns the relative profile image URL for the employee linked to the given user id,
    /// or null when no employee or no profile image exists. Default implementation returns null
    /// so existing implementations keep compiling.
    /// </summary>
    Task<string?> GetEmployeeProfileImageUrlByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
        => Task.FromResult<string?>(null);
}
