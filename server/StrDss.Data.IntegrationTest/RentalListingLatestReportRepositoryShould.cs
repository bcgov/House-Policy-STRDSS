using Microsoft.EntityFrameworkCore;
using StrDss.Common;
using StrDss.Data.Repositories;
using Xunit;

namespace StrDss.Data.IntegrationTest;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public class RentalListingLatestReportRepositoryShould : DatabaseTestBase
{
    public RentalListingLatestReportRepositoryShould(PostgresFixture fixture) : base(fixture)
    {
    }

    [Fact]
    public async Task RefreshLatestReportPeriod_RebuildMissingSummaryRowsAndRemoveStaleOnes()
    {
        var platform = RepositoryTestData.AddOrganization(DbContext, OrganizationTypes.Platform);
        var januaryReport = RepositoryTestData.AddReport(DbContext, platform, new DateOnly(2025, 1, 1));
        var februaryReport = RepositoryTestData.AddReport(DbContext, platform, new DateOnly(2025, 2, 1));
        var januarySnapshot = RepositoryTestData.AddListing(DbContext, platform, "SUMMARY-1", januaryReport);
        var februarySnapshot = RepositoryTestData.AddListing(DbContext, platform, "SUMMARY-1", februaryReport);
        var master = RepositoryTestData.AddListing(DbContext, platform, "SUMMARY-1", derivedFrom: februarySnapshot);
        DbContext.SaveChanges();

        // The summary is normally kept current by triggers. Break it in both directions.
        await DbContext.Database.ExecuteSqlRawAsync(
            "DELETE FROM dss_rental_listing_summary WHERE rental_listing_id = {0}", master.RentalListingId);
        await DbContext.Database.ExecuteSqlRawAsync(
            "INSERT INTO dss_rental_listing_summary (rental_listing_id) VALUES ({0})", januarySnapshot.RentalListingId);
        Assert.Equal(0, await DbContext.DssRentalListingSummaries.CountAsync(x => x.RentalListingId == master.RentalListingId));
        Assert.Equal(1, await DbContext.DssRentalListingSummaries.CountAsync(x => x.RentalListingId == januarySnapshot.RentalListingId));

        await using (var context = CreateDbContext())
        {
            await new RentalListingLatestReportRepository(context).RefreshLatestReportPeriodAsync();
        }

        var rebuilt = await DbContext.DssRentalListingSummaries.AsNoTracking()
            .SingleOrDefaultAsync(x => x.RentalListingId == master.RentalListingId);
        Assert.NotNull(rebuilt);
        Assert.Equal(new DateOnly(2025, 2, 1), rebuilt.LatestReportPeriodYm);
        Assert.Equal(0, await DbContext.DssRentalListingSummaries.CountAsync(x => x.RentalListingId == januarySnapshot.RentalListingId));
        Assert.Equal(0, await DbContext.DssRentalListingSummaries.CountAsync(x => x.RentalListingId == februarySnapshot.RentalListingId));
    }

    [Fact]
    public async Task RefreshLatestReportPeriod_RunAsAnAutocommitStatementAndLeaveTheConnectionClosed()
    {
        await using var context = CreateDbContext();
        var repository = new RentalListingLatestReportRepository(context);

        await repository.RefreshLatestReportPeriodAsync();
        await repository.RefreshLatestReportPeriodAsync();

        Assert.Null(context.Database.CurrentTransaction);
        Assert.Equal(System.Data.ConnectionState.Closed, context.Database.GetDbConnection().State);
    }

    [Fact]
    public async Task RefreshLatestReportPeriod_RejectAnOpenTransaction()
    {
        await using var context = CreateDbContext();
        await using var transaction = await context.Database.BeginTransactionAsync();
        var repository = new RentalListingLatestReportRepository(context);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(repository.RefreshLatestReportPeriodAsync);

        Assert.Contains("autocommit", exception.Message);
        Assert.Same(transaction, context.Database.CurrentTransaction);
    }
}
