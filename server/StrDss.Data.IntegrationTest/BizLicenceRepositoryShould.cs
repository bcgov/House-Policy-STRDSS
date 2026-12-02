using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using StrDss.Common;
using StrDss.Data.Entities;
using StrDss.Data.Repositories;
using StrDss.Model;
using Xunit;

namespace StrDss.Data.IntegrationTest;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public class BizLicenceRepositoryShould : DatabaseTestBase
{
    public BizLicenceRepositoryShould(PostgresFixture fixture) : base(fixture)
    {
    }

    private BizLicenceRepository CreateRepository(DssDbContext context) =>
        new(context, CurrentUser, NullLogger<StrDssLogger>.Instance);

    private DssBusinessLicence AddLicence(DssOrganization lg, string licenceNo, string status = "ISSUED",
        DateOnly? expiry = null)
    {
        var licence = new DssBusinessLicence
        {
            BusinessLicenceNo = licenceNo,
            ExpiryDt = expiry ?? new DateOnly(2030, 12, 31),
            LicenceStatusType = status,
            ProvidingOrganization = lg
        };
        DbContext.DssBusinessLicences.Add(licence);
        return licence;
    }

    private static BizLicenceRowUntyped Row(string licenceNo, string expiry = "2031-06-30", string status = "ISSUED") => new()
    {
        BusinessLicenceNo = licenceNo,
        ExpiryDt = expiry,
        LicenceStatusType = status,
        PhysicalRentalAddressTxt = "1 Rental Way",
        LicenceTypeTxt = "Short term rental",
        BusinessNm = "Row Business",
        BusinessOwnerNm = "Row Owner",
        AvailableBedroomsQty = "3",
        MaxGuestsAllowedQty = "6",
        IsPrincipalResidence = "Y",
        IsOwnerLivingOnsite = "N",
        InfractionDt = "2025-02-03"
    };

    [Fact]
    public async Task GetBizLicence_ProjectTheLicenceWithItsStatus()
    {
        var lg = RepositoryTestData.AddOrganization(DbContext, OrganizationTypes.LG);
        var licence = AddLicence(lg, "GET-1", "SUSPENDED", new DateOnly(2031, 1, 15));
        licence.BusinessNm = "Get Business";
        licence.AvailableBedroomsQty = 4;
        licence.IsPrincipalResidence = true;
        DbContext.SaveChanges();

        await using var context = CreateDbContext();
        var repository = CreateRepository(context);

        var actual = await repository.GetBizLicenceAsync(licence.BusinessLicenceId, CancellationToken.None);

        Assert.NotNull(actual);
        Assert.Equal(licence.BusinessLicenceId, actual.BusinessLicenceId);
        Assert.Equal("GET-1", actual.BusinessLicenceNo);
        Assert.Equal(new DateOnly(2031, 1, 15), actual.ExpiryDt);
        Assert.Equal("Get Business", actual.BusinessNm);
        Assert.Equal((short?)4, actual.AvailableBedroomsQty);
        Assert.True(actual.IsPrincipalResidence);
        Assert.Equal(lg.OrganizationId, actual.ProvidingOrganizationId);
        Assert.Equal("SUSPENDED", actual.LicenceStatusType);
        Assert.NotNull(actual.LicenceStatus);
        Assert.Equal("Suspended", actual.LicenceStatus.LicenceStatusTypeNm);
        Assert.Null(await repository.GetBizLicenceAsync(long.MaxValue, CancellationToken.None));
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task GetBizLicenceNoAndLgId_ReturnTheNumberAndOrganizationOrNulls()
    {
        var lg = RepositoryTestData.AddOrganization(DbContext, OrganizationTypes.LG);
        var licence = AddLicence(lg, "NO-AND-LG");
        DbContext.SaveChanges();

        await using var context = CreateDbContext();
        var repository = CreateRepository(context);

        Assert.Equal(("NO-AND-LG", (long?)lg.OrganizationId), await repository.GetBizLicenceNoAndLgId(licence.BusinessLicenceId));
        Assert.Equal(((string?)null, (long?)null), await repository.GetBizLicenceNoAndLgId(long.MaxValue));
    }

    [Fact]
    public async Task SearchBizLicence_MatchContainedTextCaseInsensitivelyWithinTheOrganization()
    {
        var lg = RepositoryTestData.AddOrganization(DbContext, OrganizationTypes.LG);
        var otherLg = RepositoryTestData.AddOrganization(DbContext, OrganizationTypes.LG);
        var first = AddLicence(lg, "SRCH-ABC-001");
        first.PhysicalRentalAddressTxt = "1 Search St";
        var second = AddLicence(lg, "XSRCH-ABC-002");
        AddLicence(lg, "NOT-A-MATCH");
        AddLicence(otherLg, "SRCH-ABC-003");
        DbContext.SaveChanges();

        await using var context = CreateDbContext();
        var repository = CreateRepository(context);

        var actual = await repository.SearchBizLicenceAsync(lg.OrganizationId, "srch-abc", CancellationToken.None);

        Assert.Equal(new[] { first.BusinessLicenceId, second.BusinessLicenceId }.OrderBy(x => x),
            actual.Select(x => x.BusinessLicenceId).OrderBy(x => x));
        var firstDto = actual.Single(x => x.BusinessLicenceId == first.BusinessLicenceId);
        Assert.Equal("SRCH-ABC-001", firstDto.BusinessLicenceNo);
        Assert.Equal("1 Search St", firstDto.PhysicalRentalAddressTxt);
        Assert.Equal(lg.OrganizationId, firstDto.ProvidingOrganizationId);
        Assert.Empty(await repository.SearchBizLicenceAsync(lg.OrganizationId, "no-such-licence", CancellationToken.None));
        Assert.Single(await repository.SearchBizLicenceAsync(otherLg.OrganizationId, "SRCH", CancellationToken.None));
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task GetMatchingBusinessLicenceIdAndNo_IgnoreNonAlphanumericCharactersWithinTheOrganization()
    {
        var lg = RepositoryTestData.AddOrganization(DbContext, OrganizationTypes.LG);
        var otherLg = RepositoryTestData.AddOrganization(DbContext, OrganizationTypes.LG);
        var licence = AddLicence(lg, "bl-12/3 a");
        AddLicence(otherLg, "BL-OTHER");
        DbContext.SaveChanges();

        await using var context = CreateDbContext();
        var repository = CreateRepository(context);

        var (id, number) = await repository.GetMatchingBusinessLicenceIdAndNoAsync(lg.OrganizationId, "bl123a", CancellationToken.None);

        Assert.Equal(licence.BusinessLicenceId, id);
        Assert.Equal(CommonUtils.SanitizeAndUppercaseString("bl-12/3 a"), number);
        Assert.Equal(((long?)null, (string?)null), await repository.GetMatchingBusinessLicenceIdAndNoAsync(lg.OrganizationId, "BL123", CancellationToken.None));
        Assert.Equal(((long?)null, (string?)null), await repository.GetMatchingBusinessLicenceIdAndNoAsync(lg.OrganizationId, "BLOTHER", CancellationToken.None));
        Assert.Equal(((long?)null, (string?)null), await repository.GetMatchingBusinessLicenceIdAndNoAsync(long.MaxValue, "bl123a", CancellationToken.None));
    }

    [Fact]
    public async Task GetMatchingBusinessLicenceIdAndNo_TreatQuoteCharactersAsData()
    {
        var lg = RepositoryTestData.AddOrganization(DbContext, OrganizationTypes.LG);
        AddLicence(lg, "SAFE-1");
        DbContext.SaveChanges();

        await using var context = CreateDbContext();

        var result = await CreateRepository(context)
            .GetMatchingBusinessLicenceIdAndNoAsync(lg.OrganizationId, "x' OR '1'='1", CancellationToken.None);

        Assert.Equal(((long?)null, (string?)null), result);
    }

    [Fact]
    public async Task ProcessBizLicTempTable_InsertUpdateAndDeleteLicencesForTheLocalGovernment()
    {
        var lg = RepositoryTestData.AddOrganization(DbContext, OrganizationTypes.LG);
        var otherLg = RepositoryTestData.AddOrganization(DbContext, OrganizationTypes.LG);
        AddLicence(otherLg, "OTHER-LG-LICENCE");
        DbContext.SaveChanges();

        await using (var context = CreateDbContext())
        {
            await LoadAsync(context, lg, Row("KEEP-1", "2031-06-30"), Row("DROP-1"));
        }

        var afterFirstLoad = await DbContext.DssBusinessLicences.AsNoTracking()
            .Where(x => x.ProvidingOrganizationId == lg.OrganizationId).OrderBy(x => x.BusinessLicenceNo).ToListAsync();
        Assert.Equal(new[] { "DROP-1", "KEEP-1" }, afterFirstLoad.Select(x => x.BusinessLicenceNo));
        var keep = afterFirstLoad.Single(x => x.BusinessLicenceNo == "KEEP-1");
        Assert.Equal(new DateOnly(2031, 6, 30), keep.ExpiryDt);
        Assert.Equal("ISSUED", keep.LicenceStatusType);
        Assert.Equal("1 Rental Way", keep.PhysicalRentalAddressTxt);
        Assert.Equal("Short term rental", keep.LicenceTypeTxt);
        Assert.Equal("Row Business", keep.BusinessNm);
        Assert.Equal("Row Owner", keep.BusinessOwnerNm);
        Assert.Equal((short?)3, keep.AvailableBedroomsQty);
        Assert.Equal((short?)6, keep.MaxGuestsAllowedQty);
        Assert.True(keep.IsPrincipalResidence);
        Assert.False(keep.IsOwnerLivingOnsite);
        Assert.Equal(new DateOnly(2025, 2, 3), keep.InfractionDt);

        await using (var context = CreateDbContext())
        {
            await LoadAsync(context, lg, Row("KEEP-1", "2032-01-01", "EXPIRED"), Row("NEW-1"));
        }

        var afterSecondLoad = await DbContext.DssBusinessLicences.AsNoTracking()
            .Where(x => x.ProvidingOrganizationId == lg.OrganizationId).OrderBy(x => x.BusinessLicenceNo).ToListAsync();
        Assert.Equal(new[] { "KEEP-1", "NEW-1" }, afterSecondLoad.Select(x => x.BusinessLicenceNo));
        var updated = afterSecondLoad.Single(x => x.BusinessLicenceNo == "KEEP-1");
        Assert.Equal(keep.BusinessLicenceId, updated.BusinessLicenceId);
        Assert.Equal(new DateOnly(2032, 1, 1), updated.ExpiryDt);
        Assert.Equal("EXPIRED", updated.LicenceStatusType);
        Assert.Equal(1, await DbContext.DssBusinessLicences.CountAsync(x => x.ProvidingOrganizationId == otherLg.OrganizationId));
    }

    [Fact]
    public async Task ProcessBizLicTempTable_LinkMatchingListingsAndUnlinkDeletedLicences()
    {
        var lg = RepositoryTestData.AddOrganization(DbContext, OrganizationTypes.LG);
        var subdivision = RepositoryTestData.AddOrganization(DbContext, OrganizationTypes.LGSub);
        subdivision.ManagingOrganization = lg;
        var platform = RepositoryTestData.AddOrganization(DbContext, OrganizationTypes.Platform);
        var address = RepositoryTestData.AddAddress(DbContext, matchScore: 100);
        address.ContainingOrganization = subdivision;
        var listing = RepositoryTestData.AddListing(DbContext, platform, address: address);
        // Matching ignores case, punctuation, and leading zeros.
        listing.BusinessLicenceNo = "00-bl-123";
        DbContext.SaveChanges();

        await using (var context = CreateDbContext())
        {
            await LoadAsync(context, lg, Row("BL 123"));
        }

        var licence = await DbContext.DssBusinessLicences.AsNoTracking()
            .SingleAsync(x => x.ProvidingOrganizationId == lg.OrganizationId);
        var linked = await DbContext.DssRentalListings.AsNoTracking()
            .SingleAsync(x => x.RentalListingId == listing.RentalListingId);
        Assert.Equal(licence.BusinessLicenceId, linked.GoverningBusinessLicenceId);
        Assert.Equal("BL123", linked.EffectiveBusinessLicenceNo);

        await using (var context = CreateDbContext())
        {
            await LoadAsync(context, lg, Row("A-DIFFERENT-LICENCE"));
        }

        var unlinked = await DbContext.DssRentalListings.AsNoTracking()
            .SingleAsync(x => x.RentalListingId == listing.RentalListingId);
        Assert.Null(unlinked.GoverningBusinessLicenceId);
        Assert.Equal("BL123", unlinked.EffectiveBusinessLicenceNo);
        Assert.False(await DbContext.DssBusinessLicences.AnyAsync(x => x.BusinessLicenceId == licence.BusinessLicenceId));
    }

    [Fact]
    public async Task InsertRowToBizLicTempTable_NormalizeValuesAndStoreNullsForBlankFields()
    {
        var lg = RepositoryTestData.AddOrganization(DbContext, OrganizationTypes.LG);
        DbContext.SaveChanges();

        await using var context = CreateDbContext();
        var repository = CreateRepository(context);
        await context.Database.OpenConnectionAsync();
        await repository.CreateBizLicTempTable();

        await repository.InsertRowToBizLicTempTable(new BizLicenceRowUntyped
        {
            BusinessLicenceNo = "  lower-1 ",
            ExpiryDt = "2031-06-30",
            LicenceStatusType = "ISSUED",
            AvailableBedroomsQty = "many",
            IsPrincipalResidence = "",
            IsOwnerLivingOnsite = "y",
            IsOwnerPropertyTenant = "n"
        }, lg.OrganizationId);

        var row = await context.Database.SqlQueryRaw<TempRow>(
            @"SELECT business_licence_no AS ""BusinessLicenceNo"", expiry_dt AS ""ExpiryDt"",
                     available_bedrooms_qty AS ""AvailableBedroomsQty"", is_principal_residence AS ""IsPrincipalResidence"",
                     is_owner_living_onsite AS ""IsOwnerLivingOnsite"", is_owner_property_tenant AS ""IsOwnerPropertyTenant"",
                     providing_organization_id AS ""ProvidingOrganizationId""
              FROM biz_lic_table").SingleAsync();

        Assert.Equal("LOWER-1", row.BusinessLicenceNo);
        Assert.Equal(new DateTime(2031, 6, 30), row.ExpiryDt);
        Assert.Null(row.AvailableBedroomsQty);
        Assert.Null(row.IsPrincipalResidence);
        Assert.True(row.IsOwnerLivingOnsite);
        Assert.False(row.IsOwnerPropertyTenant);
        Assert.Equal(lg.OrganizationId, row.ProvidingOrganizationId);
    }

    [Fact]
    public async Task ProcessBizLicTempTable_DoNothingWithoutATempTable()
    {
        var lg = RepositoryTestData.AddOrganization(DbContext, OrganizationTypes.LG);
        AddLicence(lg, "UNTOUCHED");
        DbContext.SaveChanges();

        await using var context = CreateDbContext();
        await CreateRepository(context).ProcessBizLicTempTable(lg.OrganizationId);

        Assert.Equal(new[] { "UNTOUCHED" },
            await DbContext.DssBusinessLicences.Where(x => x.ProvidingOrganizationId == lg.OrganizationId)
                .Select(x => x.BusinessLicenceNo).ToListAsync());
    }

    /// <summary>
    /// The temp table lives on one connection, so the whole load shares an explicitly opened connection.
    /// </summary>
    private async Task LoadAsync(DssDbContext context, DssOrganization lg, params BizLicenceRowUntyped[] rows)
    {
        var repository = CreateRepository(context);
        await context.Database.OpenConnectionAsync();
        await repository.CreateBizLicTempTable();
        foreach (var row in rows)
            await repository.InsertRowToBizLicTempTable(row, lg.OrganizationId);
        await repository.ProcessBizLicTempTable(lg.OrganizationId);
    }

    private sealed class TempRow
    {
        public string BusinessLicenceNo { get; set; } = null!;
        public DateTime ExpiryDt { get; set; }
        public short? AvailableBedroomsQty { get; set; }
        public bool? IsPrincipalResidence { get; set; }
        public bool? IsOwnerLivingOnsite { get; set; }
        public bool? IsOwnerPropertyTenant { get; set; }
        public long ProvidingOrganizationId { get; set; }
    }
}