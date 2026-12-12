using AriaHR.Modules.Organization.Application.DTOs;
using AriaHR.Modules.Organization.Application.Helpers;
using AriaHR.Modules.Organization.Application.Services;
using AriaHR.Modules.Organization.Application.UseCases.UpdateOrganization;
using AriaHR.Modules.Organization.Application.UseCases.UpdateOrganizationStatus;
using AriaHR.Modules.Organization.Domain.Enums;
using AriaHR.Shared.Enums;
using AriaHR.Modules.Organization.Infrastructure.Persistence;
using AriaHR.Modules.Organization.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AriaHR.Modules.Organization.Tests;

public class CenterAuditTests
{
    private static OrganizationDbContext GetDbContext()
    {
        var options = new DbContextOptionsBuilder<OrganizationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        return new OrganizationDbContext(options);
    }

    private sealed class EmptyLoginLookup : IOrganizationLoginLookupService
    {
        public Task<IReadOnlyDictionary<string, ManagerLoginState>> GetManagerLoginStatesAsync(
            IEnumerable<string> phoneNumbers,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyDictionary<string, ManagerLoginState>>(
                new Dictionary<string, ManagerLoginState>());
        }
    }

    [Fact]
    public void Normalizer_CollapsesNameWhitespace_AndCanonicalizesPhones()
    {
        Assert.Equal("کلینیک آریا", OrganizationValueNormalizer.NormalizeName("  کلینیک   آریا "));
        Assert.Equal("org-10", OrganizationValueNormalizer.NormalizeCode(" org-10 "));
        Assert.Equal("ORG-10", OrganizationValueNormalizer.NormalizeCode("ORG-10"));
        Assert.Equal("09121234567", OrganizationValueNormalizer.NormalizePhone("+98 912 123 4567"));
        Assert.Equal("02188887766", OrganizationValueNormalizer.NormalizePhone("۰۲۱-۸۸۸۸۷۷۶۶"));
        Assert.Null(OrganizationValueNormalizer.NormalizePhone("   "));
    }

    [Fact]
    public async Task Deactivation_RequiresReason_AndPersistsIt()
    {
        var db = GetDbContext();
        var organization = new Domain.Entities.Organization
        {
            Id = Guid.NewGuid(),
            Name = "مرکز آزمایش",
            Code = "T-01",
            OrganizationType = OrganizationType.Clinic,
            IsActive = true,
            ManagerMobile = "09121234567"
        };
        db.Organizations.Add(organization);

        // GPS + QR centers need a QR-ready work location before they can be activated.
        db.WorkLocations.Add(new Domain.Entities.WorkLocation
        {
            Id = Guid.NewGuid(),
            OrganizationId = organization.Id,
            Name = "Main Site",
            Latitude = 35.6892m,
            Longitude = 51.3890m,
            AllowedRadiusInMeters = 100m,
            IsActive = true,
            QrCodeMode = QrCodeMode.Static,
            QrCodeIdentifier = "qr-identifier",
            QrCodeEnabled = true
        });

        await db.SaveChangesAsync();

        var repository = new OrganizationRepository(db);
        var useCase = new UpdateOrganizationStatusUseCase(repository, new EmptyLoginLookup(), new WorkLocationRepository(db));
        var userId = Guid.NewGuid();

        await Assert.ThrowsAnyAsync<ArgumentException>(() =>
            useCase.ExecuteAsync(organization.Id, new CenterStatusUpdateRequestDto { IsActive = false }, userId));

        var deactivated = await useCase.ExecuteAsync(
            organization.Id,
            new CenterStatusUpdateRequestDto { IsActive = false, Reason = "پایان قرارداد همکاری" },
            userId);

        Assert.False(deactivated.IsActive);
        Assert.Equal("پایان قرارداد همکاری", deactivated.DeactivationReason);

        var stored = await db.Organizations.AsNoTracking().SingleAsync(o => o.Id == organization.Id);
        Assert.False(stored.IsActive);
        Assert.Equal("پایان قرارداد همکاری", stored.DeactivationReason);
        Assert.Equal(userId, stored.UpdatedByUserId);

        var activated = await useCase.ExecuteAsync(
            organization.Id,
            new CenterStatusUpdateRequestDto { IsActive = true },
            userId);

        Assert.True(activated.IsActive);
        Assert.Null(activated.DeactivationReason);
    }

    [Fact]
    public async Task Update_RejectsDuplicateNormalizedNameCodeAndPhone()
    {
        var db = GetDbContext();
        var first = new Domain.Entities.Organization
        {
            Id = Guid.NewGuid(),
            Name = "کلینیک پارس",
            Code = "P-01",
            Phone = "02188887766",
            OrganizationType = OrganizationType.Clinic
        };
        var second = new Domain.Entities.Organization
        {
            Id = Guid.NewGuid(),
            Name = "کلینیک آریا",
            Code = "A-01",
            Phone = "02177776655",
            OrganizationType = OrganizationType.Clinic
        };
        db.Organizations.AddRange(first, second);
        await db.SaveChangesAsync();

        var useCase = new UpdateOrganizationUseCase(new OrganizationRepository(db));

        await Assert.ThrowsAnyAsync<ArgumentException>(() => useCase.ExecuteAsync(
            second.Id,
            new UpdateOrganizationRequest
            {
                Name = "  کلینیک   پارس ",
                Code = "A-01",
                Phone = "02177776655",
                Type = OrganizationType.Clinic
            },
            Guid.NewGuid()));

        await Assert.ThrowsAnyAsync<ArgumentException>(() => useCase.ExecuteAsync(
            second.Id,
            new UpdateOrganizationRequest
            {
                Name = "کلینیک آریا",
                Code = "p-01",
                Phone = "02177776655",
                Type = OrganizationType.Clinic
            },
            Guid.NewGuid()));

        await Assert.ThrowsAnyAsync<ArgumentException>(() => useCase.ExecuteAsync(
            second.Id,
            new UpdateOrganizationRequest
            {
                Name = "کلینیک آریا",
                Code = "A-01",
                Phone = "021-8888-7766",
                Type = OrganizationType.Clinic
            },
            Guid.NewGuid()));

        var updated = await useCase.ExecuteAsync(
            second.Id,
            new UpdateOrganizationRequest
            {
                Name = "  کلینیک   آریا ",
                Code = " a-02 ",
                Phone = "۰۲۱-۷۷۷۷۷۷۷۷",
                Address = " تهران ",
                Type = OrganizationType.Laboratory
            },
            Guid.NewGuid());

        Assert.Equal("کلینیک آریا", updated.Name);
        Assert.Equal("a-02", updated.Code);
        Assert.Equal("02177777777", updated.Phone);
        Assert.Equal("تهران", updated.Address);
        Assert.Equal(OrganizationType.Laboratory, updated.OrganizationType);
    }

    [Fact]
    public async Task Update_RejectsUnknownCenter()
    {
        var useCase = new UpdateOrganizationUseCase(new OrganizationRepository(GetDbContext()));

        await Assert.ThrowsAsync<KeyNotFoundException>(() => useCase.ExecuteAsync(
            Guid.NewGuid(),
            new UpdateOrganizationRequest { Name = "x", Code = "y", Type = OrganizationType.Clinic },
            Guid.NewGuid()));
    }
}
