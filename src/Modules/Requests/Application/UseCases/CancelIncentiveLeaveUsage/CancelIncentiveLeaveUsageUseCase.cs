using AriaHR.Modules.Requests.Application.Repositories;
using AriaHR.Shared.Services;
using AriaHR.Modules.Requests.Domain.Enums;

namespace AriaHR.Modules.Requests.Application.UseCases.CancelIncentiveLeaveUsage;

public class CancelIncentiveLeaveUsageUseCase : ICancelIncentiveLeaveUsageUseCase
{
    private readonly IIncentiveLeaveUsageRepository _usageRepository;
    private readonly IEmployeeLookupService _employeeLookupService;

    public CancelIncentiveLeaveUsageUseCase(
        IIncentiveLeaveUsageRepository usageRepository,
        IEmployeeLookupService employeeLookupService)
    {
        _usageRepository = usageRepository ?? throw new ArgumentNullException(nameof(usageRepository));
        _employeeLookupService = employeeLookupService ?? throw new ArgumentNullException(nameof(employeeLookupService));
    }

    public async Task ExecuteAsync(Guid id, Guid userId, CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty) throw new ArgumentException("شناسه الزامی است.", nameof(id));
        if (userId == Guid.Empty) throw new ArgumentException("شناسه کاربر الزامی است.", nameof(userId));

        var employeeDetails = await _employeeLookupService.GetEmployeeDetailsByUserIdAsync(userId, cancellationToken);
        if (!employeeDetails.HasValue) throw new UnauthorizedAccessException("اطلاعات پرسنلی کاربر یافت نشد.");
        var (employeeId, _) = employeeDetails.Value;

        var usage = await _usageRepository.GetByIdAsync(id, cancellationToken);
        if (usage == null) throw new KeyNotFoundException("استفاده مرخصی تشویقی یافت نشد.");

        if (usage.EmployeeId != employeeId) throw new UnauthorizedAccessException("شما مجاز به لغو این درخواست نمی‌باشید.");

        if (usage.Status != RequestStatus.Pending && usage.Status != RequestStatus.Approved)
            throw new InvalidOperationException("این درخواست قابل لغو نمی‌باشد.");

        var now = DateTime.UtcNow;
        usage.Status = RequestStatus.Cancelled;
        usage.UpdatedAtUtc = now;
        usage.UpdatedByUserId = userId;

        await _usageRepository.UpdateAsync(usage, cancellationToken);
        await _usageRepository.SaveChangesAsync(cancellationToken);
    }
}