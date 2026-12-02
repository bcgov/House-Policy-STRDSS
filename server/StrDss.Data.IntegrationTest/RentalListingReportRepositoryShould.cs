using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using StrDss.Common;
using StrDss.Data.Entities;
using StrDss.Data.Repositories;
using Xunit;

namespace StrDss.Data.IntegrationTest;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public class RentalListingReportRepositoryShould : DatabaseTestBase
{
    private static readonly DateOnly January = new(2025, 1, 1);
    private static readonly DateOnly February = new(2025, 2, 1);

    public RentalListingReportRepositoryShould(PostgresFixture fixture) : base(fixture)
    {
    }

    private RentalListingReportRepository CreateRepository(DssDbContext context) =>
        new(context, CurrentUser, NullLogger<StrDssLogger>.Instance);

    private DssOrganization AddPlatform()
    {
        var platform = RepositoryTestData.AddOrganization(DbContext, OrganizationTypes.Platform);
        DbContext.SaveChanges();
        return platform;
    }

    private Task<DssRentalListing> ReloadListingAsync(long listingId) =>
        DbContext.DssRentalListings.AsNoTracking().SingleAsync(x => x.RentalListingId == listingId);

    [Fact]
    public async Task GetRentalListingReport_MatchOrganizationAndPeriod()
    {
        var platform = AddPlatform();
        var otherPlatform = AddPlatform();
        var report = RepositoryTestData.AddReport(DbContext, platform, January);
        RepositoryTestData.AddReport(DbContext, otherPlatform, January);
        DbContext.SaveChanges();

        await using var context = CreateDbContext();
        var repository = CreateRepository(context);

        var actual = await repository.GetRentalListingReportAsync(platform.OrganizationId, January);

        Assert.NotNull(actual);
        Assert.Equal(report.RentalListingReportId, actual.RentalListingReportId);
        Assert.Equal(EntityState.Unchanged, context.Entry(actual).State);
        Assert.Null(await repository.GetRentalListingReportAsync(platform.OrganizationId, February));
        Assert.Null(await repository.GetRentalListingReportAsync(long.MaxValue, January));
    }

    [Fact]
    public async Task AddRentalListingReport_PersistTheReportOnSaveOnly()
    {
        var platform = AddPlatform();
        var report = new DssRentalListingReport
        {
            ProvidingOrganizationId = platform.OrganizationId,
            ReportPeriodYm = February,
            IsCurrent = true
        };

        await using (var context = CreateDbContext())
        {
            await CreateRepository(context).AddRentalListingReportAsync(report);

            Assert.False(await DbContext.DssRentalListingReports.AnyAsync(x => x.ProvidingOrganizationId == platform.OrganizationId));
            context.SaveChanges();
        }

        var saved = await DbContext.DssRentalListingReports.AsNoTracking()
            .SingleAsync(x => x.ProvidingOrganizationId == platform.OrganizationId);
        Assert.Equal(report.RentalListingReportId, saved.RentalListingReportId);
        Assert.Equal(February, saved.ReportPeriodYm);
        Assert.True(saved.IsCurrent);
    }

    [Fact]
    public async Task GetRentalListing_ReturnTheReportSnapshotWithItsAddress()
    {
        var platform = AddPlatform();
        var otherPlatform = AddPlatform();
        var januaryReport = RepositoryTestData.AddReport(DbContext, platform, January);
        var februaryReport = RepositoryTestData.AddReport(DbContext, platform, February);
        var address = RepositoryTestData.AddAddress(DbContext, "1 Snapshot Rd, Victoria, BC");
        var snapshot = RepositoryTestData.AddListing(DbContext, platform, "SNAP-1", januaryReport, address: address);
        RepositoryTestData.AddListing(DbContext, platform, "SNAP-1", derivedFrom: snapshot);
        RepositoryTestData.AddListing(DbContext, otherPlatform, "SNAP-1", RepositoryTestData.AddReport(DbContext, otherPlatform, January));
        DbContext.SaveChanges();

        await using var context = CreateDbContext();
        var repository = CreateRepository(context);

        var actual = await repository.GetRentalListingAsync(januaryReport.RentalListingReportId, platform.OrganizationId, "SNAP-1");

        Assert.NotNull(actual);
        Assert.Equal(snapshot.RentalListingId, actual.RentalListingId);
        Assert.NotNull(actual.LocatingPhysicalAddress);
        Assert.Equal("1 Snapshot Rd, Victoria, BC", actual.LocatingPhysicalAddress.OriginalAddressTxt);
        Assert.Null(await repository.GetRentalListingAsync(februaryReport.RentalListingReportId, platform.OrganizationId, "SNAP-1"));
        Assert.Null(await repository.GetRentalListingAsync(januaryReport.RentalListingReportId, platform.OrganizationId, "OTHER"));
        Assert.Null(await repository.GetRentalListingAsync(januaryReport.RentalListingReportId, otherPlatform.OrganizationId, "SNAP-1"));
    }

    [Fact]
    public async Task AddRentalListing_PersistTheListingOnSaveOnly()
    {
        var platform = AddPlatform();
        var report = RepositoryTestData.AddReport(DbContext, platform, January);
        DbContext.SaveChanges();
        var listing = new DssRentalListing
        {
            PlatformListingNo = "ADDED-1",
            OfferingOrganizationId = platform.OrganizationId,
            IncludingRentalListingReportId = report.RentalListingReportId,
            NightsBookedQty = 12,
            SeparateReservationsQty = 3,
            IsCurrent = true
        };

        await using (var context = CreateDbContext())
        {
            await CreateRepository(context).AddRentalListingAsync(listing);

            Assert.False(await DbContext.DssRentalListings.AnyAsync(x => x.OfferingOrganizationId == platform.OrganizationId));
            context.SaveChanges();
        }

        var saved = await ReloadListingAsync(listing.RentalListingId);
        Assert.Equal("ADDED-1", saved.PlatformListingNo);
        Assert.Equal(report.RentalListingReportId, saved.IncludingRentalListingReportId);
        Assert.Equal((short?)12, saved.NightsBookedQty);
        Assert.Equal((short?)3, saved.SeparateReservationsQty);
    }

    [Fact]
    public async Task GetMasterListing_ReturnTheMasterWithAddressAndSourceSnapshotReport()
    {
        var platform = AddPlatform();
        var januaryReport = RepositoryTestData.AddReport(DbContext, platform, January);
        var februaryReport = RepositoryTestData.AddReport(DbContext, platform, February);
        var address = RepositoryTestData.AddAddress(DbContext, "2 Master Rd, Victoria, BC");
        RepositoryTestData.AddListing(DbContext, platform, "MASTER-1", januaryReport);
        var februarySnapshot = RepositoryTestData.AddListing(DbContext, platform, "MASTER-1", februaryReport);
        var master = RepositoryTestData.AddListing(DbContext, platform, "MASTER-1", derivedFrom: februarySnapshot, address: address);
        RepositoryTestData.AddListing(DbContext, platform, "SNAPSHOT-ONLY", januaryReport);
        DbContext.SaveChanges();

        await using var context = CreateDbContext();
        var repository = CreateRepository(context);

        var actual = await repository.GetMasterListingAsync(platform.OrganizationId, "MASTER-1");

        Assert.NotNull(actual);
        Assert.Equal(master.RentalListingId, actual.RentalListingId);
        Assert.Null(actual.IncludingRentalListingReportId);
        Assert.Equal("2 Master Rd, Victoria, BC", actual.LocatingPhysicalAddress?.OriginalAddressTxt);
        Assert.Equal(februarySnapshot.RentalListingId, actual.DerivedFromRentalListing?.RentalListingId);
        Assert.Equal(February, actual.DerivedFromRentalListing?.IncludingRentalListingReport?.ReportPeriodYm);
        Assert.Null(await repository.GetMasterListingAsync(platform.OrganizationId, "SNAPSHOT-ONLY"));
        Assert.Null(await repository.GetMasterListingAsync(platform.OrganizationId, "MISSING"));
    }

    [Fact]
    public async Task DeleteListingContacts_RemoveOnlyTheListingsContactsOnSave()
    {
        var platform = AddPlatform();
        var listing = RepositoryTestData.AddListing(DbContext, platform);
        var otherListing = RepositoryTestData.AddListing(DbContext, platform);
        DbContext.SaveChanges();
        await RepositoryTestData.ResyncIdentitySequenceAsync(DbContext, "dss_rental_listing_contact", "rental_listing_contact_id");
        DbContext.DssRentalListingContacts.AddRange(
            new DssRentalListingContact { ContactedThroughRentalListingId = listing.RentalListingId, IsPropertyOwner = true, FullNm = "Owner" },
            new DssRentalListingContact { ContactedThroughRentalListingId = listing.RentalListingId, IsPropertyOwner = false, FullNm = "Manager" },
            new DssRentalListingContact { ContactedThroughRentalListingId = otherListing.RentalListingId, IsPropertyOwner = true, FullNm = "Other owner" });
        DbContext.SaveChanges();

        await using (var context = CreateDbContext())
        {
            CreateRepository(context).DeleteListingContacts(listing.RentalListingId);

            Assert.Equal(2, await DbContext.DssRentalListingContacts.CountAsync(x => x.ContactedThroughRentalListingId == listing.RentalListingId));
            context.SaveChanges();
        }

        Assert.Empty(await DbContext.DssRentalListingContacts.Where(x => x.ContactedThroughRentalListingId == listing.RentalListingId).ToListAsync());
        Assert.Equal(new[] { "Other owner" },
            await DbContext.DssRentalListingContacts.Where(x => x.ContactedThroughRentalListingId == otherListing.RentalListingId)
                .Select(x => x.FullNm!).ToListAsync());
    }

    [Fact]
    public async Task UpdateInactiveListings_DeactivateMastersNotInThePlatformsLatestReport()
    {
        var platform = AddPlatform();
        var otherPlatform = AddPlatform();
        var januaryReport = RepositoryTestData.AddReport(DbContext, platform, January);
        var februaryReport = RepositoryTestData.AddReport(DbContext, platform, February);
        var otherJanuary = RepositoryTestData.AddReport(DbContext, otherPlatform, January);
        var otherFebruary = RepositoryTestData.AddReport(DbContext, otherPlatform, February);
        var staleSnapshot = RepositoryTestData.AddListing(DbContext, platform, "STALE", januaryReport);
        var currentSnapshot = RepositoryTestData.AddListing(DbContext, platform, "CURRENT", februaryReport);
        var otherStaleSnapshot = RepositoryTestData.AddListing(DbContext, otherPlatform, "STALE", otherJanuary);
        RepositoryTestData.AddListing(DbContext, otherPlatform, "OTHER-CURRENT", otherFebruary);
        var staleMaster = RepositoryTestData.AddListing(DbContext, platform, "STALE", derivedFrom: staleSnapshot);
        var currentMaster = RepositoryTestData.AddListing(DbContext, platform, "CURRENT", derivedFrom: currentSnapshot);
        var otherStaleMaster = RepositoryTestData.AddListing(DbContext, otherPlatform, "STALE", derivedFrom: otherStaleSnapshot);
        var alreadyInactive = RepositoryTestData.AddListing(DbContext, platform, "INACTIVE", derivedFrom: staleSnapshot);
        foreach (var master in new[] { staleMaster, currentMaster, otherStaleMaster })
        {
            master.IsActive = true;
            master.IsNew = true;
            master.ListingStatusType = "N";
        }
        alreadyInactive.IsActive = false;
        alreadyInactive.IsNew = false;
        alreadyInactive.ListingStatusType = "I";
        DbContext.SaveChanges();

        await using (var context = CreateDbContext())
        {
            await CreateRepository(context).UpdateInactiveListings(platform.OrganizationId);
        }

        var stale = await ReloadListingAsync(staleMaster.RentalListingId);
        Assert.False(stale.IsActive);
        Assert.False(stale.IsNew);
        Assert.Equal("I", stale.ListingStatusType);
        var current = await ReloadListingAsync(currentMaster.RentalListingId);
        Assert.True(current.IsActive);
        Assert.True(current.IsNew);
        Assert.Equal("N", current.ListingStatusType);
        var other = await ReloadListingAsync(otherStaleMaster.RentalListingId);
        Assert.True(other.IsActive);
        Assert.Equal("N", other.ListingStatusType);
        var inactive = await ReloadListingAsync(alreadyInactive.RentalListingId);
        Assert.False(inactive.IsActive);
        Assert.Equal("I", inactive.ListingStatusType);
    }

    [Fact]
    public async Task UpdateInactiveListings_DoNothingWhenThePlatformHasNoReportedListings()
    {
        var platform = AddPlatform();
        RepositoryTestData.AddReport(DbContext, platform, January);
        var master = RepositoryTestData.AddListing(DbContext, platform);
        master.IsActive = true;
        master.ListingStatusType = "N";
        DbContext.SaveChanges();

        await using (var context = CreateDbContext())
        {
            await CreateRepository(context).UpdateInactiveListings(platform.OrganizationId);
        }

        var saved = await ReloadListingAsync(master.RentalListingId);
        Assert.True(saved.IsActive);
        Assert.Equal("N", saved.ListingStatusType);
    }

    [Fact]
    public async Task UpdateListingStatus_MarkTheListingNewWhenThePlatformHasNoReportedListings()
    {
        var platform = AddPlatform();
        var master = RepositoryTestData.AddListing(DbContext, platform);
        DbContext.SaveChanges();

        await using (var context = CreateDbContext())
        {
            await CreateRepository(context).UpdateListingStatus(platform.OrganizationId, master.RentalListingId);
            context.SaveChanges();
        }

        var saved = await ReloadListingAsync(master.RentalListingId);
        Assert.True(saved.IsActive);
        Assert.True(saved.IsNew);
        Assert.Equal("N", saved.ListingStatusType);
    }

    [Theory]
    [InlineData(true, false, true, true, "N")]   // first reported in the latest report
    [InlineData(true, true, true, false, "A")]   // reported before and again in the latest report
    [InlineData(false, true, false, false, "A")] // missing from the latest report
    public async Task UpdateListingStatus_DeriveActiveAndNewFromTheLatestReportAndListingHistory(
        bool inLatestReport, bool inOlderReport, bool expectedActive, bool expectedNew, string expectedStatus)
    {
        var platform = AddPlatform();
        var olderReport = RepositoryTestData.AddReport(DbContext, platform, January);
        var latestReport = RepositoryTestData.AddReport(DbContext, platform, February);
        // Another listing keeps the February report the latest one that has listings.
        RepositoryTestData.AddListing(DbContext, platform, "OTHER", latestReport);
        var olderSnapshot = inOlderReport ? RepositoryTestData.AddListing(DbContext, platform, "STATUS-1", olderReport) : null;
        var latestSnapshot = inLatestReport ? RepositoryTestData.AddListing(DbContext, platform, "STATUS-1", latestReport) : null;
        var master = RepositoryTestData.AddListing(DbContext, platform, "STATUS-1", derivedFrom: latestSnapshot ?? olderSnapshot);
        DbContext.SaveChanges();

        await using (var context = CreateDbContext())
        {
            await CreateRepository(context).UpdateListingStatus(platform.OrganizationId, master.RentalListingId);
            context.SaveChanges();
        }

        var saved = await ReloadListingAsync(master.RentalListingId);
        Assert.Equal(expectedActive, saved.IsActive);
        Assert.Equal(expectedNew, saved.IsNew);
        Assert.Equal(expectedStatus, saved.ListingStatusType);
    }

    [Fact]
    public async Task GetYtdValuesOfListing_SumTheCurrentAndPreviousElevenMonthsForTheListing()
    {
        var platform = AddPlatform();
        var otherPlatform = AddPlatform();
        var reports = new[]
        {
            (Period: new DateOnly(2024, 1, 1), Nights: (short)1, Reservations: (short)1),
            (Period: new DateOnly(2024, 2, 1), Nights: (short)2, Reservations: (short)1),
            (Period: new DateOnly(2024, 12, 1), Nights: (short)3, Reservations: (short)2),
            (Period: new DateOnly(2025, 1, 1), Nights: (short)4, Reservations: (short)3),
            (Period: new DateOnly(2025, 2, 1), Nights: (short)5, Reservations: (short)5)
        };
        foreach (var (period, nights, reservations) in reports)
        {
            var report = RepositoryTestData.AddReport(DbContext, platform, period);
            RepositoryTestData.AddListing(DbContext, platform, "YTD-1", report, nightsBooked: nights, separateReservations: reservations);
            RepositoryTestData.AddListing(DbContext, platform, "YTD-OTHER", report, nightsBooked: 100, separateReservations: 100);
            var otherReport = RepositoryTestData.AddReport(DbContext, otherPlatform, period);
            RepositoryTestData.AddListing(DbContext, otherPlatform, "YTD-1", otherReport, nightsBooked: 100, separateReservations: 100);
        }
        DbContext.SaveChanges();

        await using var context = CreateDbContext();
        var repository = CreateRepository(context);

        Assert.Equal(((short)9, (short)6), await repository.GetYtdValuesOfListingAsync(January, platform.OrganizationId, "YTD-1"));
        Assert.Equal(((short)6, (short)4), await repository.GetYtdValuesOfListingAsync(new DateOnly(2024, 12, 1), platform.OrganizationId, "YTD-1"));
        Assert.Equal(((short)0, (short)0), await repository.GetYtdValuesOfListingAsync(January, platform.OrganizationId, "NO-SUCH-LISTING"));
        Assert.Equal(((short)0, (short)0), await repository.GetYtdValuesOfListingAsync(new DateOnly(2020, 1, 1), platform.OrganizationId, "YTD-1"));
        Assert.Equal(((short)0, (short)0), await repository.GetYtdValuesOfListingAsync(January, long.MaxValue, "YTD-1"));
    }
}
