using AriaHR.Modules.Scheduling.Application.DTOs;
using AriaHR.Modules.Scheduling.Application.Mappings;
using AriaHR.Modules.Scheduling.Application.Repositories;
using AriaHR.Modules.Scheduling.Application.Shifts;
using AriaHR.Modules.Scheduling.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace AriaHR.Modules.Scheduling.Application.UseCases.DefineShift;

public class DefineShiftUseCase : IDefineShiftUseCase
{
    private readonly IShiftRepository _shiftRepository;
    private readonly ILogger<DefineShiftUseCase>? _logger;

    public DefineShiftUseCase(
        IShiftRepository shiftRepository,
        ILogger<DefineShiftUseCase>? logger = null)
    {
        _shiftRepository = shiftRepository ?? throw new ArgumentNullException(nameof(shiftRepository));
        _logger = logger;
    }

    public async Task<ShiftDto> ExecuteAsync(
        DefineShiftRequest request,
        Guid targetOrganizationId,
        Guid? createdByUserId = null,
        CancellationToken cancellationToken = default)
    {
        if (request == null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        if (targetOrganizationId == Guid.Empty)
        {
            throw new ArgumentException("شناسه سازمان الزامی است.");
        }

        ShiftTimeRules.ValidateNameAndTimes(request.Name, request.StartTime, request.EndTime);

        string normalizedName = request.Name.Trim();

        bool exists = await _shiftRepository.ExistsByNameAsync(
            normalizedName,
            targetOrganizationId,
            excludeShiftId: null,
            cancellationToken);

        if (exists)
        {
            throw new InvalidOperationException("شیفتی با این نام در این سازمان قبلاً ثبت شده است.");
        }

        var shift = new Shift
        {
            Id = Guid.NewGuid(),
            OrganizationId = targetOrganizationId,
            Name = normalizedName,
            StartTime = request.StartTime,
            EndTime = request.EndTime,
            IsActive = request.IsActive,
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = createdByUserId
        };

        await _shiftRepository.AddAsync(shift, cancellationToken);
        await _shiftRepository.SaveChangesAsync(cancellationToken);

        _logger?.LogInformation(
            "Shift created: ShiftId={ShiftId} OrganizationId={OrganizationId} CreatedByUserId={CreatedByUserId} IsOvernight={IsOvernight}",
            shift.Id,
            shift.OrganizationId,
            createdByUserId,
            ShiftTimeRules.IsOvernight(shift.StartTime, shift.EndTime));

        return shift.ToDto();
    }
}
