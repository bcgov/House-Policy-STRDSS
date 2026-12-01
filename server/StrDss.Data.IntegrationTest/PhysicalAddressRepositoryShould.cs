using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NetTopologySuite.Geometries;
using StrDss.Common;
using StrDss.Data.Entities;
using StrDss.Data.Repositories;
using Xunit;

namespace StrDss.Data.IntegrationTest;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public class PhysicalAddressRepositoryShould : DatabaseTestBase
{
    public PhysicalAddressRepositoryShould(PostgresFixture fixture) : base(fixture)
    {
    }

    private PhysicalAddressRepository CreateRepository(DssDbContext context) =>
        new(context, CurrentUser, NullLogger<StrDssLogger>.Instance);

    /// <summary>
    /// Takes every existing address out of the clean-up candidate set so a test controls the whole set.
    /// </summary>
    private Task<int> ExcludeExistingAddressesFromCleanUpAsync() =>
        DbContext.DssPhysicalAddresses
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.IsMatchVerified, true));

    [Fact]
    public async Task AddPhysicalAddress_PersistTheAddressOnSaveOnly()
    {
        var originalAddress = $"{RepositoryTestData.Unique("add_", 40)} Main St, Victoria, BC";
        var address = new DssPhysicalAddress
        {
            OriginalAddressTxt = originalAddress,
            MatchAddressTxt = "123 Main St, Victoria, BC",
            MatchScoreAmt = 95,
            CivicNo = "123",
            StreetNm = "Main",
            LocalityNm = "Victoria",
            ProvinceCd = "BC"
        };

        await using (var context = CreateDbContext())
        {
            await CreateRepository(context).AddPhysicalAddressAsync(address);

            Assert.False(await DbContext.DssPhysicalAddresses.AnyAsync(x => x.OriginalAddressTxt == originalAddress));
            context.SaveChanges();
        }

        var saved = await DbContext.DssPhysicalAddresses.AsNoTracking()
            .SingleAsync(x => x.OriginalAddressTxt == originalAddress);
        Assert.Equal(address.PhysicalAddressId, saved.PhysicalAddressId);
        Assert.True(saved.PhysicalAddressId > 0);
        Assert.Equal("123 Main St, Victoria, BC", saved.MatchAddressTxt);
        Assert.Equal((short)95, saved.MatchScoreAmt);
        Assert.Equal("123", saved.CivicNo);
        Assert.Equal("Main", saved.StreetNm);
        Assert.Equal("Victoria", saved.LocalityNm);
        Assert.Equal("BC", saved.ProvinceCd);
    }

    [Fact]
    public async Task GetPhysicalAddressFromMasterListing_ReturnTheMasterListingAddressOnly()
    {
        var platform = RepositoryTestData.AddOrganization(DbContext, OrganizationTypes.Platform);
        var otherPlatform = RepositoryTestData.AddOrganization(DbContext, OrganizationTypes.Platform);
        var masterAddress = RepositoryTestData.AddAddress(DbContext, "1 Master St, Victoria, BC");
        var snapshotAddress = RepositoryTestData.AddAddress(DbContext, "2 Snapshot St, Victoria, BC");
        var report = RepositoryTestData.AddReport(DbContext, platform, new DateOnly(2025, 1, 1));
        var snapshot = RepositoryTestData.AddListing(DbContext, platform, "SHARED-1", report, address: snapshotAddress);
        RepositoryTestData.AddListing(DbContext, platform, "SHARED-1", derivedFrom: snapshot, address: masterAddress);
        RepositoryTestData.AddListing(DbContext, platform, "SNAPSHOT-ONLY", report, address: snapshotAddress);
        DbContext.SaveChanges();

        await using var context = CreateDbContext();
        var repository = CreateRepository(context);

        var actual = await repository.GetPhysicalAdderssFromMasterListingAsync(
            platform.OrganizationId, "SHARED-1", "ignored");

        Assert.NotNull(actual);
        Assert.Equal(masterAddress.PhysicalAddressId, actual.PhysicalAddressId);
        Assert.Equal("1 Master St, Victoria, BC", actual.OriginalAddressTxt);
        Assert.Null(await repository.GetPhysicalAdderssFromMasterListingAsync(platform.OrganizationId, "SNAPSHOT-ONLY", ""));
        Assert.Null(await repository.GetPhysicalAdderssFromMasterListingAsync(platform.OrganizationId, "MISSING", ""));
        Assert.Null(await repository.GetPhysicalAdderssFromMasterListingAsync(otherPlatform.OrganizationId, "SHARED-1", ""));
    }

    [Fact]
    public async Task GetPhysicalAddressFromMasterListing_ReturnNullWhenTheMasterListingHasNoAddress()
    {
        var platform = RepositoryTestData.AddOrganization(DbContext, OrganizationTypes.Platform);
        RepositoryTestData.AddListing(DbContext, platform, "NO-ADDRESS");
        DbContext.SaveChanges();

        await using var context = CreateDbContext();

        Assert.Null(await CreateRepository(context)
            .GetPhysicalAdderssFromMasterListingAsync(platform.OrganizationId, "NO-ADDRESS", ""));
    }

    [Fact]
    public async Task GetPhysicalAddressesToCleanUp_ReturnLowScoringUnreviewedAddressesInIdOrder()
    {
        await ExcludeExistingAddressesFromCleanUpAsync();
        var candidateLow = RepositoryTestData.AddAddress(DbContext, matchScore: 0);
        var candidateBoundary = RepositoryTestData.AddAddress(DbContext, matchScore: 89);
        var candidateFlagsFalse = RepositoryTestData.AddAddress(DbContext, matchScore: 50);
        candidateFlagsFalse.IsMatchCorrected = false;
        candidateFlagsFalse.IsMatchVerified = false;
        var highScore = RepositoryTestData.AddAddress(DbContext, matchScore: 90);
        var noScore = RepositoryTestData.AddAddress(DbContext, matchScore: null);
        var verified = RepositoryTestData.AddAddress(DbContext, matchScore: 10);
        verified.IsMatchVerified = true;
        var corrected = RepositoryTestData.AddAddress(DbContext, matchScore: 10);
        corrected.IsMatchCorrected = true;
        var processing = RepositoryTestData.AddAddress(DbContext, matchScore: 10);
        processing.IsSystemProcessing = true;
        var notProcessing = RepositoryTestData.AddAddress(DbContext, matchScore: 20);
        notProcessing.IsSystemProcessing = false;
        DbContext.SaveChanges();

        await using var context = CreateDbContext();
        var actual = await CreateRepository(context).GetPhysicalAddressesToCleanUpAsync();

        var expectedIds = new[] { candidateLow, candidateBoundary, candidateFlagsFalse }
            .Select(x => x.PhysicalAddressId).OrderBy(x => x).ToList();
        Assert.Equal(expectedIds, actual.Select(x => x.PhysicalAddressId).ToList());
        Assert.DoesNotContain(actual, x => new[] { highScore, noScore, verified, corrected, processing, notProcessing }
            .Any(excluded => excluded.PhysicalAddressId == x.PhysicalAddressId));
        // Tracked, because the clean-up job edits and saves them.
        Assert.All(actual, x => Assert.Equal(EntityState.Unchanged, context.Entry(x).State));
    }

    [Fact]
    public async Task GetPhysicalAddressesToCleanUp_ReturnAtMostThreeHundredLowestIds()
    {
        await ExcludeExistingAddressesFromCleanUpAsync();
        var added = Enumerable.Range(0, 305)
            .Select(_ => RepositoryTestData.AddAddress(DbContext, matchScore: 5))
            .ToList();
        DbContext.SaveChanges();

        await using var context = CreateDbContext();
        var actual = await CreateRepository(context).GetPhysicalAddressesToCleanUpAsync();

        Assert.Equal(300, actual.Count);
        Assert.Equal(added.Select(x => x.PhysicalAddressId).OrderBy(x => x).Take(300),
            actual.Select(x => x.PhysicalAddressId));
    }

    [Fact]
    public async Task GetPhysicalAddressesToCleanUp_ReturnEmptyWhenNoAddressNeedsCleanUp()
    {
        await ExcludeExistingAddressesFromCleanUpAsync();

        await using var context = CreateDbContext();

        Assert.Empty(await CreateRepository(context).GetPhysicalAddressesToCleanUpAsync());
    }

    [Fact]
    public async Task ReloadAddress_RefreshTheTrackedEntityFromTheDatabase()
    {
        var address = RepositoryTestData.AddAddress(DbContext, matchScore: 10);
        DbContext.SaveChanges();

        await using var context = CreateDbContext();
        var repository = CreateRepository(context);
        var tracked = await context.DssPhysicalAddresses.SingleAsync(x => x.PhysicalAddressId == address.PhysicalAddressId);
        await DbContext.DssPhysicalAddresses.Where(x => x.PhysicalAddressId == address.PhysicalAddressId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.MatchScoreAmt, (short?)99)
                .SetProperty(x => x.MatchAddressTxt, "Corrected by another process"));
        Assert.Equal((short?)10, tracked.MatchScoreAmt);

        await repository.ReloadAddressAsync(tracked);

        Assert.Equal((short?)99, tracked.MatchScoreAmt);
        Assert.Equal("Corrected by another process", tracked.MatchAddressTxt);
        Assert.Equal(EntityState.Unchanged, context.Entry(tracked).State);
    }

    [Fact]
    public async Task ReplaceAddress_PointTheListingAtTheNewAddressAndKeepTheOldOne()
    {
        var platform = RepositoryTestData.AddOrganization(DbContext, OrganizationTypes.Platform);
        var oldAddress = RepositoryTestData.AddAddress(DbContext, "10 Old St, Victoria, BC");
        var listing = RepositoryTestData.AddListing(DbContext, platform, address: oldAddress);
        DbContext.SaveChanges();
        var newAddressText = $"{RepositoryTestData.Unique("new_", 40)} New St, Victoria, BC";

        await using (var context = CreateDbContext())
        {
            var repository = CreateRepository(context);
            var tracked = await context.DssRentalListings.Include(x => x.LocatingPhysicalAddress)
                .SingleAsync(x => x.RentalListingId == listing.RentalListingId);
            var newAddress = new DssPhysicalAddress { OriginalAddressTxt = newAddressText, MatchScoreAmt = 100 };

            repository.ReplaceAddress(tracked, newAddress);

            Assert.Same(newAddress, tracked.LocatingPhysicalAddress);
            Assert.Equal(EntityState.Added, context.Entry(newAddress).State);
            context.SaveChanges();
        }

        var saved = await DbContext.DssRentalListings.AsNoTracking()
            .Include(x => x.LocatingPhysicalAddress)
            .SingleAsync(x => x.RentalListingId == listing.RentalListingId);
        Assert.NotNull(saved.LocatingPhysicalAddress);
        Assert.Equal(newAddressText, saved.LocatingPhysicalAddress.OriginalAddressTxt);
        Assert.NotEqual(oldAddress.PhysicalAddressId, saved.LocatingPhysicalAddressId);
        Assert.True(await DbContext.DssPhysicalAddresses.AnyAsync(x => x.PhysicalAddressId == oldAddress.PhysicalAddressId));
    }

    [Fact]
    public async Task CopyAddress_ReturnAnUntrackedCopyOfTheColumnValuesWithoutNavigations()
    {
        var organization = RepositoryTestData.AddOrganization(DbContext, OrganizationTypes.LGSub);
        var original = RepositoryTestData.AddAddress(DbContext, "55 Copy St, Victoria, BC", matchScore: 77);
        original.ContainingOrganization = organization;
        original.CivicNo = "55";
        original.StreetNm = "Copy";
        original.IsExempt = true;
        DbContext.SaveChanges();

        await using var context = CreateDbContext();
        var tracked = await context.DssPhysicalAddresses.Include(x => x.ContainingOrganization)
            .SingleAsync(x => x.PhysicalAddressId == original.PhysicalAddressId);

        var copy = CreateRepository(context).CopyAddress(tracked);

        Assert.NotSame(tracked, copy);
        Assert.Equal(EntityState.Detached, context.Entry(copy).State);
        Assert.Equal(EntityState.Unchanged, context.Entry(tracked).State);
        Assert.Equal(tracked.OriginalAddressTxt, copy.OriginalAddressTxt);
        Assert.Equal((short?)77, copy.MatchScoreAmt);
        Assert.Equal("55", copy.CivicNo);
        Assert.Equal("Copy", copy.StreetNm);
        Assert.True(copy.IsExempt);
        Assert.Equal(organization.OrganizationId, copy.ContainingOrganizationId);
        Assert.Null(copy.ContainingOrganization);
        Assert.Empty(copy.DssRentalListings);
    }

    [Fact]
    public async Task CopyAddress_CopyGeometryValues()
    {
        var original = RepositoryTestData.AddAddress(DbContext, "56 Geometry St, Victoria, BC");
        DbContext.SaveChanges();
        await using var context = CreateDbContext();
        var tracked = await context.DssPhysicalAddresses.SingleAsync(x => x.PhysicalAddressId == original.PhysicalAddressId);
        tracked.LocationGeometry = new Point(-123.3656, 48.4284) { SRID = 3005 };

        var copy = CreateRepository(context).CopyAddress(tracked);

        Assert.NotNull(copy.LocationGeometry);
        Assert.Equal(tracked.LocationGeometry.AsText(), copy.LocationGeometry.AsText());
    }
}
