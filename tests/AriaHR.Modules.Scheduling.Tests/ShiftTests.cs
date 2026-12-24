using AriaHR.Modules.Scheduling.Application.DTOs;
using AriaHR.Modules.Scheduling.Application.UseCases.AssignShift;
using AriaHR.Modules.Scheduling.Application.UseCases.DefineShift;
using AriaHR.Modules.Scheduling.Application.UseCases.DeleteShift;
using AriaHR.Modules.Scheduling.Application.UseCases.GetActiveShifts;
using AriaHR.Modules.Scheduling.Application.UseCases.DeactivateShift;
using AriaHR.Modules.Scheduling.Application.UseCases.GetShiftById;
using AriaHR.Modules.Scheduling.Application.UseCases.UpdateShift;
using AriaHR.Modules.Scheduling.Infrastructure.Persistence;
using AriaHR.Modules.Scheduling.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AriaHR.Modules.Scheduling.Tests;

public class ShiftTests
{
    private SchedulingDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<SchedulingDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        return new SchedulingDbContext(options);
    }

    [Fact]
    public async Task DefineShift_WithValidData_ShouldCreateShiftSuccessfully()
    {
        // Arrange
        using var dbContext = CreateDbContext();
        var repository = new ShiftRepository(dbContext);
        var useCase = new DefineShiftUseCase(repository);

        var orgId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var request = new DefineShiftRequest(
            Name: "شیفت روزانه",
            StartTime: new TimeOnly(8, 0),
            EndTime: new TimeOnly(16, 0),
            IsActive: true
        );

        // Act
        var result = await useCase.ExecuteAsync(request, orgId, userId);

        // Assert
        Assert.NotNull(result);
        Assert.NotEqual(Guid.Empty, result.Id);
        Assert.Equal(orgId, result.OrganizationId);
        Assert.Equal("شیفت روزانه", result.Name);
        Assert.Equal(new TimeOnly(8, 0), result.StartTime);
        Assert.Equal(new TimeOnly(16, 0), result.EndTime);
        Assert.True(result.IsActive);
        Assert.Equal(480, result.DurationMinutes);

        var entity = await dbContext.Shifts.FindAsync(result.Id);
        Assert.NotNull(entity);
        Assert.Equal("شیفت روزانه", entity.Name);
        Assert.Equal(userId, entity.CreatedByUserId);
    }

    [Fact]
    public async Task DefineShift_WithDuplicateNameInSameOrg_ShouldThrowException()
    {
        // Arrange
        using var dbContext = CreateDbContext();
        var repository = new ShiftRepository(dbContext);
        var useCase = new DefineShiftUseCase(repository);

        var orgId = Guid.NewGuid();
        var request = new DefineShiftRequest(
            Name: "شیفت شب",
            StartTime: new TimeOnly(20, 0),
            EndTime: new TimeOnly(4, 0),
            IsActive: true
        );

        await useCase.ExecuteAsync(request, orgId);

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => useCase.ExecuteAsync(request, orgId));
    }

    [Fact]
    public async Task DefineShift_WithDuplicateNameDifferentCasingOrSpaces_ShouldThrowException()
    {
        using var dbContext = CreateDbContext();
        var repository = new ShiftRepository(dbContext);
        var useCase = new DefineShiftUseCase(repository);

        var orgId = Guid.NewGuid();
        await useCase.ExecuteAsync(new DefineShiftRequest("Morning Shift", new TimeOnly(8, 0), new TimeOnly(16, 0)), orgId);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            useCase.ExecuteAsync(new DefineShiftRequest("  morning shift  ", new TimeOnly(9, 0), new TimeOnly(17, 0)), orgId));
    }

    [Fact]
    public async Task DefineShift_WithSameNameInAnotherOrg_ShouldSucceed()
    {
        using var dbContext = CreateDbContext();
        var repository = new ShiftRepository(dbContext);
        var useCase = new DefineShiftUseCase(repository);

        var org1 = Guid.NewGuid();
        var org2 = Guid.NewGuid();

        await useCase.ExecuteAsync(new DefineShiftRequest("Morning", new TimeOnly(8, 0), new TimeOnly(16, 0)), org1);
        var result = await useCase.ExecuteAsync(new DefineShiftRequest("Morning", new TimeOnly(8, 0), new TimeOnly(16, 0)), org2);

        Assert.Equal(org2, result.OrganizationId);
    }

    [Fact]
    public async Task DefineShift_WithOvernightTimes_ShouldBeSupportedAndDurationCalculated()
    {
        using var dbContext = CreateDbContext();
        var repository = new ShiftRepository(dbContext);
        var useCase = new DefineShiftUseCase(repository);

        var orgId = Guid.NewGuid();
        var result = await useCase.ExecuteAsync(
            new DefineShiftRequest("Night", new TimeOnly(20, 0), new TimeOnly(4, 0)),
            orgId);

        Assert.Equal(new TimeOnly(20, 0), result.StartTime);
        Assert.Equal(new TimeOnly(4, 0), result.EndTime);
        Assert.Equal(480, result.DurationMinutes);
    }

    [Fact]
    public async Task DefineShift_WithEqualStartAndEndTimes_ShouldThrowArgumentException()
    {
        using var dbContext = CreateDbContext();
        var repository = new ShiftRepository(dbContext);
        var useCase = new DefineShiftUseCase(repository);

        var request = new DefineShiftRequest("Invalid", new TimeOnly(8, 0), new TimeOnly(8, 0));

        await Assert.ThrowsAsync<ArgumentException>(() => useCase.ExecuteAsync(request, Guid.NewGuid()));
        Assert.Empty(dbContext.Shifts);
    }

    [Fact]
    public async Task DefineShift_WithEmptyName_ShouldThrowArgumentException()
    {
        using var dbContext = CreateDbContext();
        var repository = new ShiftRepository(dbContext);
        var useCase = new DefineShiftUseCase(repository);

        var request = new DefineShiftRequest("   ", new TimeOnly(8, 0), new TimeOnly(16, 0));

        await Assert.ThrowsAsync<ArgumentException>(() => useCase.ExecuteAsync(request, Guid.NewGuid()));
    }

    [Fact]
    public async Task DefineShift_WithTooLongName_ShouldThrowArgumentException()
    {
        using var dbContext = CreateDbContext();
        var repository = new ShiftRepository(dbContext);
        var useCase = new DefineShiftUseCase(repository);

        var request = new DefineShiftRequest(new string('a', 201), new TimeOnly(8, 0), new TimeOnly(16, 0));

        await Assert.ThrowsAsync<ArgumentException>(() => useCase.ExecuteAsync(request, Guid.NewGuid()));
    }

    [Fact]
    public async Task GetActiveShifts_ShouldReturnOnlyActiveNonDeletedShiftsForOrg()
    {
        // Arrange
        using var dbContext = CreateDbContext();
        var repository = new ShiftRepository(dbContext);
        var defineUseCase = new DefineShiftUseCase(repository);
        var getActiveUseCase = new GetActiveShiftsUseCase(repository);

        var org1 = Guid.NewGuid();
        var org2 = Guid.NewGuid();

        await defineUseCase.ExecuteAsync(new DefineShiftRequest("شیفت ۱", new TimeOnly(8, 0), new TimeOnly(16, 0), IsActive: true), org1);
        await defineUseCase.ExecuteAsync(new DefineShiftRequest("شیفت ۲", new TimeOnly(16, 0), new TimeOnly(0, 0), IsActive: false), org1);
        await defineUseCase.ExecuteAsync(new DefineShiftRequest("شیفت ۳", new TimeOnly(8, 0), new TimeOnly(16, 0), IsActive: true), org2);

        // Act
        var resultOrg1 = await getActiveUseCase.ExecuteAsync(org1);

        // Assert
        Assert.Single(resultOrg1);
        Assert.Equal("شیفت ۱", resultOrg1[0].Name);
        Assert.Equal(480, resultOrg1[0].DurationMinutes);
    }

    [Fact]
    public async Task GetShiftById_WithValidOrgId_ShouldReturnShift()
    {
        // Arrange
        using var dbContext = CreateDbContext();
        var repository = new ShiftRepository(dbContext);
        var defineUseCase = new DefineShiftUseCase(repository);
        var getByIdUseCase = new GetShiftByIdUseCase(repository);

        var orgId = Guid.NewGuid();
        var created = await defineUseCase.ExecuteAsync(new DefineShiftRequest("شیفت عصر", new TimeOnly(14, 0), new TimeOnly(22, 0)), orgId);

        // Act
        var result = await getByIdUseCase.ExecuteAsync(created.Id, orgId);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(created.Id, result.Id);
        Assert.Equal("شیفت عصر", result.Name);
        Assert.Equal(480, result.DurationMinutes);
    }

    [Fact]
    public async Task GetShiftById_WithWrongOrgId_ShouldReturnNull()
    {
        // Arrange
        using var dbContext = CreateDbContext();
        var repository = new ShiftRepository(dbContext);
        var defineUseCase = new DefineShiftUseCase(repository);
        var getByIdUseCase = new GetShiftByIdUseCase(repository);

        var org1 = Guid.NewGuid();
        var org2 = Guid.NewGuid();
        var created = await defineUseCase.ExecuteAsync(new DefineShiftRequest("شیفت عصر", new TimeOnly(14, 0), new TimeOnly(22, 0)), org1);

        // Act
        var result = await getByIdUseCase.ExecuteAsync(created.Id, org2);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task UpdateShift_WithValidData_ShouldUpdateFieldsAndAudit()
    {
        using var dbContext = CreateDbContext();
        var repository = new ShiftRepository(dbContext);
        var defineUseCase = new DefineShiftUseCase(repository);
        var updateUseCase = new UpdateShiftUseCase(repository);

        var orgId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var created = await defineUseCase.ExecuteAsync(new DefineShiftRequest("Day", new TimeOnly(8, 0), new TimeOnly(16, 0)), orgId);

        var result = await updateUseCase.ExecuteAsync(
            created.Id,
            new UpdateShiftRequest("Night", new TimeOnly(22, 0), new TimeOnly(6, 0), IsActive: false),
            orgId,
            userId);

        Assert.Equal("Night", result.Name);
        Assert.Equal(new TimeOnly(22, 0), result.StartTime);
        Assert.Equal(new TimeOnly(6, 0), result.EndTime);
        Assert.False(result.IsActive);
        Assert.Equal(480, result.DurationMinutes);
        Assert.Equal(userId, result.DeactivatedByUserId);
        Assert.NotNull(result.DeactivatedAtUtc);

        var entity = await dbContext.Shifts.FindAsync(created.Id);
        Assert.NotNull(entity);
        Assert.Equal(userId, entity.UpdatedByUserId);
    }

    [Fact]
    public async Task UpdateShift_WithOwnName_ShouldNotBeTreatedAsDuplicate()
    {
        using var dbContext = CreateDbContext();
        var repository = new ShiftRepository(dbContext);
        var defineUseCase = new DefineShiftUseCase(repository);
        var updateUseCase = new UpdateShiftUseCase(repository);

        var orgId = Guid.NewGuid();
        var created = await defineUseCase.ExecuteAsync(new DefineShiftRequest("Day", new TimeOnly(8, 0), new TimeOnly(16, 0)), orgId);

        var result = await updateUseCase.ExecuteAsync(
            created.Id,
            new UpdateShiftRequest("Day", new TimeOnly(9, 0), new TimeOnly(17, 0)),
            orgId);

        Assert.Equal("Day", result.Name);
        Assert.Equal(new TimeOnly(9, 0), result.StartTime);
    }

    [Fact]
    public async Task UpdateShift_WithDuplicateName_ShouldThrowInvalidOperationException()
    {
        using var dbContext = CreateDbContext();
        var repository = new ShiftRepository(dbContext);
        var defineUseCase = new DefineShiftUseCase(repository);
        var updateUseCase = new UpdateShiftUseCase(repository);

        var orgId = Guid.NewGuid();
        await defineUseCase.ExecuteAsync(new DefineShiftRequest("Day", new TimeOnly(8, 0), new TimeOnly(16, 0)), orgId);
        var second = await defineUseCase.ExecuteAsync(new DefineShiftRequest("Evening", new TimeOnly(16, 0), new TimeOnly(0, 0)), orgId);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            updateUseCase.ExecuteAsync(second.Id, new UpdateShiftRequest("Day", new TimeOnly(16, 0), new TimeOnly(0, 0)), orgId));
    }

    [Fact]
    public async Task UpdateShift_WithEqualTimes_ShouldThrowArgumentException()
    {
        using var dbContext = CreateDbContext();
        var repository = new ShiftRepository(dbContext);
        var defineUseCase = new DefineShiftUseCase(repository);
        var updateUseCase = new UpdateShiftUseCase(repository);

        var orgId = Guid.NewGuid();
        var created = await defineUseCase.ExecuteAsync(new DefineShiftRequest("Day", new TimeOnly(8, 0), new TimeOnly(16, 0)), orgId);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            updateUseCase.ExecuteAsync(created.Id, new UpdateShiftRequest("Day", new TimeOnly(8, 0), new TimeOnly(8, 0)), orgId));
    }

    [Fact]
    public async Task UpdateShift_ForAnotherOrganization_ShouldThrowKeyNotFoundException()
    {
        using var dbContext = CreateDbContext();
        var repository = new ShiftRepository(dbContext);
        var defineUseCase = new DefineShiftUseCase(repository);
        var updateUseCase = new UpdateShiftUseCase(repository);

        var org1 = Guid.NewGuid();
        var org2 = Guid.NewGuid();
        var created = await defineUseCase.ExecuteAsync(new DefineShiftRequest("Day", new TimeOnly(8, 0), new TimeOnly(16, 0)), org1);

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            updateUseCase.ExecuteAsync(created.Id, new UpdateShiftRequest("Hacked", new TimeOnly(8, 0), new TimeOnly(16, 0)), org2));

        var entity = await dbContext.Shifts.FindAsync(created.Id);
        Assert.Equal("Day", entity!.Name);
    }

    [Fact]
    public async Task DeleteShift_WithoutAssignments_ShouldSoftDeleteAndHideFromNormalQueries()
    {
        using var dbContext = CreateDbContext();
        var repository = new ShiftRepository(dbContext);
        var defineUseCase = new DefineShiftUseCase(repository);
        var getActiveUseCase = new GetActiveShiftsUseCase(repository);
        var getByIdUseCase = new GetShiftByIdUseCase(repository);
        var deleteUseCase = new DeleteShiftUseCase(repository);

        var orgId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var created = await defineUseCase.ExecuteAsync(new DefineShiftRequest("Day", new TimeOnly(8, 0), new TimeOnly(16, 0)), orgId);

        await deleteUseCase.ExecuteAsync(created.Id, userId, orgId);

        var resultById = await getByIdUseCase.ExecuteAsync(created.Id, orgId);
        var active = await getActiveUseCase.ExecuteAsync(orgId);

        Assert.Null(resultById);
        Assert.Empty(active);

        var entity = await dbContext.Shifts.FindAsync(created.Id);
        Assert.NotNull(entity);
        Assert.True(entity.IsDeleted);
        Assert.False(entity.IsActive);
        Assert.Equal(userId, entity.DeletedByUserId);
        Assert.NotNull(entity.DeletedAtUtc);

        // The name can be reused because the soft-deleted row is excluded from uniqueness checks.
        var recreated = await defineUseCase.ExecuteAsync(new DefineShiftRequest("Day", new TimeOnly(8, 0), new TimeOnly(16, 0)), orgId);
        Assert.NotEqual(created.Id, recreated.Id);
    }

    [Fact]
    public async Task DeleteShift_WithAssignments_ShouldThrowInvalidOperationExceptionAndKeepShift()
    {
        using var dbContext = CreateDbContext();
        var shiftRepository = new ShiftRepository(dbContext);
        var assignmentRepository = new ShiftAssignmentRepository(dbContext);
        var defineUseCase = new DefineShiftUseCase(shiftRepository);
        var assignUseCase = new AssignShiftUseCase(assignmentRepository, shiftRepository);
        var deleteUseCase = new DeleteShiftUseCase(shiftRepository);

        var orgId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var shift = await defineUseCase.ExecuteAsync(new DefineShiftRequest("Day", new TimeOnly(8, 0), new TimeOnly(16, 0)), orgId);
        await assignUseCase.ExecuteAsync(new AssignShiftRequest(Guid.NewGuid(), shift.Id, new DateOnly(2026, 12, 23)), orgId, userId);

        await Assert.ThrowsAsync<InvalidOperationException>(() => deleteUseCase.ExecuteAsync(shift.Id, userId, orgId));

        var entity = await dbContext.Shifts.FindAsync(shift.Id);
        Assert.NotNull(entity);
        Assert.False(entity.IsDeleted);
        Assert.True(entity.IsActive);
    }

    [Fact]
    public async Task DeleteShift_ForAnotherOrganization_ShouldThrowKeyNotFoundException()
    {
        using var dbContext = CreateDbContext();
        var repository = new ShiftRepository(dbContext);
        var defineUseCase = new DefineShiftUseCase(repository);
        var deleteUseCase = new DeleteShiftUseCase(repository);

        var org1 = Guid.NewGuid();
        var org2 = Guid.NewGuid();
        var created = await defineUseCase.ExecuteAsync(new DefineShiftRequest("Day", new TimeOnly(8, 0), new TimeOnly(16, 0)), org1);

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            deleteUseCase.ExecuteAsync(created.Id, Guid.NewGuid(), org2));

        var entity = await dbContext.Shifts.FindAsync(created.Id);
        Assert.False(entity!.IsDeleted);
    }

    [Fact]
    public async Task DeleteShift_AlreadyDeleted_ShouldThrowKeyNotFoundException()
    {
        using var dbContext = CreateDbContext();
        var repository = new ShiftRepository(dbContext);
        var defineUseCase = new DefineShiftUseCase(repository);
        var deleteUseCase = new DeleteShiftUseCase(repository);

        var orgId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var created = await defineUseCase.ExecuteAsync(new DefineShiftRequest("Day", new TimeOnly(8, 0), new TimeOnly(16, 0)), orgId);

        await deleteUseCase.ExecuteAsync(created.Id, userId, orgId);

        await Assert.ThrowsAsync<KeyNotFoundException>(() => deleteUseCase.ExecuteAsync(created.Id, userId, orgId));
    }

    [Fact]
    public async Task AssignShift_WithInactiveShift_ShouldThrowInvalidOperationException()
    {
        using var dbContext = CreateDbContext();
        var shiftRepository = new ShiftRepository(dbContext);
        var assignmentRepository = new ShiftAssignmentRepository(dbContext);
        var defineUseCase = new DefineShiftUseCase(shiftRepository);
        var assignUseCase = new AssignShiftUseCase(assignmentRepository, shiftRepository);

        var orgId = Guid.NewGuid();
        var shift = await defineUseCase.ExecuteAsync(
            new DefineShiftRequest("Inactive", new TimeOnly(8, 0), new TimeOnly(16, 0), IsActive: false),
            orgId);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            assignUseCase.ExecuteAsync(new AssignShiftRequest(Guid.NewGuid(), shift.Id, new DateOnly(2026, 12, 23)), orgId, Guid.NewGuid()));
    }

    [Fact]
    public void SchedulingModel_ShouldDefineShiftConstraintsAndIndexes()
    {
        using var dbContext = CreateDbContext();

        var shiftType = dbContext.Model.FindEntityType(typeof(AriaHR.Modules.Scheduling.Domain.Entities.Shift))!;
        var nameProperty = shiftType.FindProperty("Name")!;
        var updatedAtProperty = shiftType.FindProperty("UpdatedAtUtc")!;

        Assert.Equal(200, nameProperty.GetMaxLength());
        Assert.True(updatedAtProperty.IsConcurrencyToken);

        var uniqueShiftIndex = shiftType.GetIndexes()
            .Single(i => i.GetDatabaseName() == "IX_Shifts_OrganizationId_Name");
        Assert.True(uniqueShiftIndex.IsUnique);
        Assert.Equal("[IsDeleted] = 0", uniqueShiftIndex.GetFilter());

        var assignmentType = dbContext.Model.FindEntityType(typeof(AriaHR.Modules.Scheduling.Domain.Entities.ShiftAssignment))!;
        var uniqueAssignmentIndex = assignmentType.GetIndexes()
            .Single(i => i.GetDatabaseName() == "IX_ShiftAssignments_EmployeeId_Date");
        Assert.True(uniqueAssignmentIndex.IsUnique);
        Assert.Equal("[IsDeleted] = 0", uniqueAssignmentIndex.GetFilter());
    }

    [Fact]
    public async Task GetShiftById_OvernightShift_ReturnsOvernightFlagAndDuration()
    {
        using var dbContext = CreateDbContext();
        var repository = new ShiftRepository(dbContext);
        var defineUseCase = new DefineShiftUseCase(repository);
        var getByIdUseCase = new GetShiftByIdUseCase(repository);

        var orgId = Guid.NewGuid();
        var created = await defineUseCase.ExecuteAsync(
            new DefineShiftRequest("Night Shift", new TimeOnly(20, 0), new TimeOnly(4, 0)), orgId);

        var result = await getByIdUseCase.ExecuteAsync(created.Id, orgId);

        Assert.NotNull(result);
        Assert.True(result.IsOvernight);
        Assert.Equal(480, result.DurationMinutes);
        Assert.Equal(created.CreatedAtUtc, result.CreatedAtUtc);
    }

    [Fact]
    public async Task GetShiftById_InactiveShift_ReturnsDeactivationReasonAndDate()
    {
        using var dbContext = CreateDbContext();
        var repository = new ShiftRepository(dbContext);
        var defineUseCase = new DefineShiftUseCase(repository);
        var deactivateUseCase = new DeactivateShiftUseCase(repository);
        var getByIdUseCase = new GetShiftByIdUseCase(repository);

        var orgId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var created = await defineUseCase.ExecuteAsync(
            new DefineShiftRequest("Day Shift", new TimeOnly(8, 0), new TimeOnly(16, 0)), orgId);

        await deactivateUseCase.ExecuteAsync(created.Id, "No longer needed", userId, orgId);

        var result = await getByIdUseCase.ExecuteAsync(created.Id, orgId);

        Assert.NotNull(result);
        Assert.False(result.IsActive);
        Assert.Equal("No longer needed", result.DeactivationReason);
        Assert.NotNull(result.DeactivatedAtUtc);
    }

    [Fact]
    public async Task GetShiftById_NotFound_ReturnsNull()
    {
        using var dbContext = CreateDbContext();
        var repository = new ShiftRepository(dbContext);
        var getByIdUseCase = new GetShiftByIdUseCase(repository);

        var result = await getByIdUseCase.ExecuteAsync(Guid.NewGuid(), Guid.NewGuid());

        Assert.Null(result);
    }
}
