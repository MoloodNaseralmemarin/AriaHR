using AriaHR.Modules.Organization.Application.DTOs;

namespace AriaHR.Modules.Organization.Application.Services;

public interface IEmployeeIdentityService
{
    Task<EmployeeDto> CreateEmployeeWithUserAsync(
        CreateEmployeeRequest request,
        Guid organizationId,
        Guid createdByUserId,
        CancellationToken cancellationToken = default);

    Task<IEnumerable<EmployeeDto>> GetEmployeesByOrganizationAsync(
        Guid organizationId,
        CancellationToken cancellationToken = default);

    Task<EmployeeDto?> GetEmployeeByIdAsync(
        Guid employeeId,
        bool isSystemAdmin,
        Guid? userOrganizationId,
        CancellationToken cancellationToken = default);

    Task<EmployeeDto> UpdateEmployeeAsync(
        Guid employeeId,
        UpdateEmployeeRequest request,
        Guid currentUserId,
        bool isSystemAdmin,
        Guid? userOrganizationId,
        CancellationToken cancellationToken = default);

    Task<EmployeeDto> SetEmployeeActiveAsync(
        Guid employeeId,
        bool isActive,
        Guid currentUserId,
        bool isSystemAdmin,
        Guid? userOrganizationId,
        CancellationToken cancellationToken = default);

    Task DeleteEmployeeAsync(
        Guid employeeId,
        Guid currentUserId,
        bool isSystemAdmin,
        Guid? userOrganizationId,
        CancellationToken cancellationToken = default);

    Task<EmployeeProfileImageResult?> GetEmployeeProfileImageAsync(
        Guid employeeId,
        CancellationToken cancellationToken = default);
}
