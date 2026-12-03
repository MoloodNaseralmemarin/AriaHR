using AriaHR.Shared.Enums;
using AriaHR.Shared.Services;

namespace AriaHR.Modules.Attendance.Application.UseCases;

public class GetMyAttendanceMethodUseCase : IGetMyAttendanceMethodUseCase
{
    private readonly ICurrentUserService _currentUserService;
    private readonly IEmployeeLookupService _employeeLookupService;
    private readonly IOrganizationLookupService _organizationLookupService;

    public GetMyAttendanceMethodUseCase(
        ICurrentUserService currentUserService,
        IEmployeeLookupService employeeLookupService,
        IOrganizationLookupService organizationLookupService)
    {
        _currentUserService = currentUserService ?? throw new ArgumentNullException(nameof(currentUserService));
        _employeeLookupService = employeeLookupService ?? throw new ArgumentNullException(nameof(employeeLookupService));
        _organizationLookupService = organizationLookupService ?? throw new ArgumentNullException(nameof(organizationLookupService));
    }

    public async Task<AttendanceMethod> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var userId = _currentUserService.UserId;
        if (userId == Guid.Empty)
        {
            throw new UnauthorizedAccessException("کاربر احراز هویت نشده است.");
        }

        var employeeDetails = await _employeeLookupService.GetEmployeeDetailsByUserIdAsync(userId, cancellationToken);
        if (!employeeDetails.HasValue)
        {
            throw new InvalidOperationException("اطلاعات کارمندی برای کاربر جاری یافت نشد.");
        }

        // The organization always comes from the authenticated employee record, never from the request.
        var (_, organizationId) = employeeDetails.Value;

        return await _organizationLookupService.GetAttendanceMethodAsync(organizationId, cancellationToken);
    }
}
