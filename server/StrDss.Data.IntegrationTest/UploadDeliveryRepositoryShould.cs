using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using StrDss.Common;
using StrDss.Data.Entities;
using StrDss.Data.Repositories;
using Xunit;

namespace StrDss.Data.IntegrationTest;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public class UploadDeliveryRepositoryShould : DatabaseTestBase
{
    public UploadDeliveryRepositoryShould(PostgresFixture fixture) : base(fixture)
    {
    }

    private UploadDeliveryRepository CreateRepository(DssDbContext context) =>
        new(context, CurrentUser, NullLogger<StrDssLogger>.Instance);

    /// <summary>
    /// Takes every existing upload line out of the processing queue so a test controls the whole queue.
    /// </summary>
    private Task<int> EmptyProcessingQueueAsync() =>
        DbContext.DssUploadLines.ExecuteUpdateAsync(setters => setters.SetProperty(x => x.IsProcessed, true));

    private DssOrganization AddPlatform()
    {
        var platform = RepositoryTestData.AddOrganization(DbContext, OrganizationTypes.Platform);
        DbContext.SaveChanges();
        return platform;
    }

    private DssUploadDelivery AddUploadWithLine(DssOrganization platform, string type = UploadDeliveryTypes.ListingData,
        DateOnly? period = null, bool isProcessed = false, bool isValidationFailure = false, bool isSystemFailure = false,
        Guid? uploadUserGuid = null, string registrationStatus = UploadStatus.NotApplicable)
    {
        var upload = RepositoryTestData.AddUploadDelivery(DbContext, platform, type, period,
            uploadUserGuid: uploadUserGuid, registrationStatus: registrationStatus);
        RepositoryTestData.AddUploadLine(DbContext, upload, platform.OrganizationCd, RepositoryTestData.Unique("R", 50),
            isProcessed, isValidationFailure, isSystemFailure);
        DbContext.SaveChanges();
        return upload;
    }

    [Fact]
    public async Task AddUploadDelivery_PersistTheUploadOnSaveOnly()
    {
        var platform = AddPlatform();
        var hash = RepositoryTestData.Unique("add_", 64);
        var upload = new DssUploadDelivery
        {
            UploadDeliveryType = UploadDeliveryTypes.ListingData,
            ReportPeriodYm = new DateOnly(2025, 4, 1),
            SourceHashDsc = hash,
            ProvidingOrganizationId = platform.OrganizationId,
            UploadStatus = UploadStatus.Pending,
            RegistrationStatus = UploadStatus.NotApplicable,
            UploadLinesTotal = 7,
            UploadDate = DateTime.UtcNow
        };

        await using (var context = CreateDbContext())
        {
            await CreateRepository(context).AddUploadDeliveryAsync(upload, CancellationToken.None);

            Assert.False(await DbContext.DssUploadDeliveries.AnyAsync(x => x.SourceHashDsc == hash));
            context.SaveChanges();
        }

        var saved = await DbContext.DssUploadDeliveries.AsNoTracking().SingleAsync(x => x.SourceHashDsc == hash);
        Assert.Equal(upload.UploadDeliveryId, saved.UploadDeliveryId);
        Assert.True(saved.UploadDeliveryId > 0);
        Assert.Equal(new DateOnly(2025, 4, 1), saved.ReportPeriodYm);
        Assert.Equal(platform.OrganizationId, saved.ProvidingOrganizationId);
        Assert.Equal(7, saved.UploadLinesTotal);
    }

    [Fact]
    public async Task IsDuplicateRentalReportUpload_RequirePeriodOrganizationAndHashToMatch()
    {
        var platform = AddPlatform();
        var otherPlatform = AddPlatform();
        var upload = RepositoryTestData.AddUploadDelivery(DbContext, platform, periodYm: new DateOnly(2025, 2, 1), hash: "dup-hash");
        var noPeriod = RepositoryTestData.AddUploadDelivery(DbContext, platform, UploadDeliveryTypes.LicenceData, hash: "licence-hash");
        DbContext.SaveChanges();

        await using var context = CreateDbContext();
        var repository = CreateRepository(context);

        Assert.True(await repository.IsDuplicateRentalReportUploadAsync(upload.ReportPeriodYm, platform.OrganizationId, "dup-hash", CancellationToken.None));
        Assert.False(await repository.IsDuplicateRentalReportUploadAsync(new DateOnly(2025, 3, 1), platform.OrganizationId, "dup-hash", CancellationToken.None));
        Assert.False(await repository.IsDuplicateRentalReportUploadAsync(upload.ReportPeriodYm, otherPlatform.OrganizationId, "dup-hash", CancellationToken.None));
        Assert.False(await repository.IsDuplicateRentalReportUploadAsync(upload.ReportPeriodYm, platform.OrganizationId, "other-hash", CancellationToken.None));
        Assert.True(await repository.IsDuplicateRentalReportUploadAsync(noPeriod.ReportPeriodYm, platform.OrganizationId, "licence-hash", CancellationToken.None));
        Assert.False(await repository.IsDuplicateRentalReportUploadAsync(null, platform.OrganizationId, "dup-hash", CancellationToken.None));
    }

    [Fact]
    public async Task GetUploadToProcess_ReturnTheFirstUploadByOrganizationPeriodThenArrival()
    {
        await EmptyProcessingQueueAsync();
        var first = AddPlatform();
        var second = AddPlatform();
        AddUploadWithLine(second, period: new DateOnly(2024, 1, 1));
        var march = AddUploadWithLine(first, period: new DateOnly(2024, 3, 1));
        var februaryFirstArrival = AddUploadWithLine(first, period: new DateOnly(2024, 2, 1));
        var februarySecondArrival = AddUploadWithLine(first, period: new DateOnly(2024, 2, 1));
        AddUploadWithLine(first, UploadDeliveryTypes.TakedownData, new DateOnly(2023, 1, 1));
        AddUploadWithLine(first, period: new DateOnly(2023, 1, 1), isProcessed: true);

        await using var context = CreateDbContext();
        var repository = CreateRepository(context);

        var next = await repository.GetUploadToProcessAsync(UploadDeliveryTypes.ListingData);

        Assert.NotNull(next);
        Assert.Equal(februaryFirstArrival.UploadDeliveryId, next.UploadDeliveryId);
        Assert.NotNull(next.ProvidingOrganization);
        Assert.Equal(first.OrganizationId, next.ProvidingOrganization.OrganizationId);

        foreach (var expected in new[] { februarySecondArrival, march })
        {
            await DbContext.DssUploadLines.Where(x => x.IncludingUploadDeliveryId == next.UploadDeliveryId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.IsProcessed, true));
            await using var nextContext = CreateDbContext();
            next = await CreateRepository(nextContext).GetUploadToProcessAsync(UploadDeliveryTypes.ListingData);

            Assert.NotNull(next);
            Assert.Equal(expected.UploadDeliveryId, next.UploadDeliveryId);
        }
    }

    [Fact]
    public async Task GetUploadToProcess_ReturnNullWhenNoUploadOfTheTypeHasUnprocessedLines()
    {
        await EmptyProcessingQueueAsync();
        var platform = AddPlatform();
        AddUploadWithLine(platform, UploadDeliveryTypes.TakedownData);
        AddUploadWithLine(platform, isProcessed: true);

        await using var context = CreateDbContext();
        var repository = CreateRepository(context);

        Assert.Null(await repository.GetUploadToProcessAsync(UploadDeliveryTypes.ListingData));
        Assert.NotNull(await repository.GetUploadToProcessAsync(UploadDeliveryTypes.TakedownData));
    }

    [Fact]
    public async Task GetNonTakedownUploadToProcess_ReturnTheOldestNonTakedownUpload()
    {
        await EmptyProcessingQueueAsync();
        var platform = AddPlatform();
        AddUploadWithLine(platform, UploadDeliveryTypes.TakedownData);
        var oldest = AddUploadWithLine(platform, UploadDeliveryTypes.LicenceData);
        var newer = AddUploadWithLine(platform, UploadDeliveryTypes.ListingData, new DateOnly(2024, 1, 1));
        AddUploadWithLine(platform, UploadDeliveryTypes.ListingData, new DateOnly(2024, 2, 1), isProcessed: true);

        await using (var context = CreateDbContext())
        {
            var actual = await CreateRepository(context).GetNonTakedownUploadToProcessAsync();

            Assert.NotNull(actual);
            Assert.Equal(oldest.UploadDeliveryId, actual.UploadDeliveryId);
            Assert.NotNull(actual.ProvidingOrganization);
        }

        await DbContext.DssUploadLines.Where(x => x.IncludingUploadDeliveryId == oldest.UploadDeliveryId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.IsProcessed, true));
        await using (var context = CreateDbContext())
        {
            Assert.Equal(newer.UploadDeliveryId,
                (await CreateRepository(context).GetNonTakedownUploadToProcessAsync())!.UploadDeliveryId);
        }

        await DbContext.DssUploadLines.Where(x => x.IncludingUploadDeliveryId == newer.UploadDeliveryId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.IsProcessed, true));
        await using (var context = CreateDbContext())
        {
            Assert.Null(await CreateRepository(context).GetNonTakedownUploadToProcessAsync());
        }
    }

    [Fact]
    public async Task GetUploadsToProcessForOneYear_ExcludeOldUploadsAndKeepProcessingOrder()
    {
        await EmptyProcessingQueueAsync();
        var first = AddPlatform();
        var second = AddPlatform();
        var secondOrg = AddUploadWithLine(second, period: new DateOnly(2024, 1, 1));
        var later = AddUploadWithLine(first, period: new DateOnly(2024, 3, 1));
        var earlier = AddUploadWithLine(first, period: new DateOnly(2024, 2, 1));
        var tooOld = AddUploadWithLine(first, period: new DateOnly(2022, 1, 1));
        AddUploadWithLine(first, UploadDeliveryTypes.TakedownData, new DateOnly(2024, 1, 1));
        AddUploadWithLine(first, period: new DateOnly(2024, 4, 1), isProcessed: true);
        // The audit trigger stamps UpdDtm, so it is disabled to back-date one upload.
        await DbContext.Database.ExecuteSqlRawAsync("ALTER TABLE dss_upload_delivery DISABLE TRIGGER USER");
        await DbContext.DssUploadDeliveries.Where(x => x.UploadDeliveryId == tooOld.UploadDeliveryId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.UpdDtm, DateTime.UtcNow.AddMonths(-13)));
        await DbContext.Database.ExecuteSqlRawAsync("ALTER TABLE dss_upload_delivery ENABLE TRIGGER USER");

        await using var context = CreateDbContext();
        var actual = await CreateRepository(context).GetUploadsToProcessForOneYearAsync(UploadDeliveryTypes.ListingData);

        Assert.Equal(
            new[] { earlier.UploadDeliveryId, later.UploadDeliveryId, secondOrg.UploadDeliveryId },
            actual.Select(x => x.UploadDeliveryId));
        Assert.All(actual, x => Assert.NotNull(x.ProvidingOrganization));
    }

    [Fact]
    public async Task UploadLineQueries_ReturnOnlyUnprocessedLinesOfTheUpload()
    {
        var platform = AddPlatform();
        var upload = RepositoryTestData.AddUploadDelivery(DbContext, platform);
        var otherUpload = RepositoryTestData.AddUploadDelivery(DbContext, platform);
        var pending = RepositoryTestData.AddUploadLine(DbContext, upload, "ORG-A", "REC-1");
        var pendingTwo = RepositoryTestData.AddUploadLine(DbContext, upload, "ORG-B", "REC-2");
        RepositoryTestData.AddUploadLine(DbContext, upload, "ORG-A", "REC-3", isProcessed: true);
        RepositoryTestData.AddUploadLine(DbContext, otherUpload, "ORG-A", "REC-1");
        DbContext.SaveChanges();

        await using var context = CreateDbContext();
        var repository = CreateRepository(context);

        var line = await repository.GetUploadLineAsync(upload.UploadDeliveryId, "ORG-A", "REC-1");
        Assert.NotNull(line);
        Assert.Equal(pending.UploadLineId, line.UploadLineId);
        Assert.Null(await repository.GetUploadLineAsync(upload.UploadDeliveryId, "ORG-A", "REC-3"));
        Assert.Null(await repository.GetUploadLineAsync(upload.UploadDeliveryId, "ORG-B", "REC-1"));
        Assert.Null(await repository.GetUploadLineAsync(long.MaxValue, "ORG-A", "REC-1"));

        var toProcess = await repository.GetUploadLinesToProcessAsync(upload.UploadDeliveryId);
        Assert.Equal(new[] { ("ORG-A", "REC-1"), ("ORG-B", "REC-2") },
            toProcess.Select(x => (x.OrgCd, x.SourceRecordNo)).OrderBy(x => x.Item2));

        var entities = await repository.GetUploadLineEntitiesToProcessAsync(upload.UploadDeliveryId);
        Assert.Equal(new[] { pending.UploadLineId, pendingTwo.UploadLineId }.OrderBy(x => x),
            entities.Select(x => x.UploadLineId).OrderBy(x => x));
        Assert.All(entities, x => Assert.Equal(EntityState.Unchanged, context.Entry(x).State));
        Assert.Equal(3, await repository.GetTotalNumberOfUploadLines(upload.UploadDeliveryId));
        Assert.Equal(0, await repository.GetTotalNumberOfUploadLines(long.MaxValue));
    }

    [Fact]
    public async Task UploadLineErrorQueries_ReportFailedLines()
    {
        var platform = AddPlatform();
        var upload = RepositoryTestData.AddUploadDelivery(DbContext, platform);
        var cleanUpload = RepositoryTestData.AddUploadDelivery(DbContext, platform);
        var clean = RepositoryTestData.AddUploadLine(DbContext, upload, "ORG", "CLEAN");
        var validation = RepositoryTestData.AddUploadLine(DbContext, upload, "ORG", "BAD-1", isValidationFailure: true, errorText: "validation error");
        var system = RepositoryTestData.AddUploadLine(DbContext, upload, "ORG", "BAD-2", isSystemFailure: true, errorText: "system error");
        validation.RegistrationTxt = "registration text";
        RepositoryTestData.AddUploadLine(DbContext, cleanUpload, "ORG", "CLEAN");
        DbContext.SaveChanges();

        await using var context = CreateDbContext();
        var repository = CreateRepository(context);

        Assert.Equal(new[] { validation.UploadLineId, system.UploadLineId }.OrderBy(x => x),
            (await repository.GetUploadLineIdsWithErrorsAsync(upload.UploadDeliveryId, false, CancellationToken.None)).OrderBy(x => x));
        Assert.Equal(new[] { clean.UploadLineId, validation.UploadLineId, system.UploadLineId }.OrderBy(x => x),
            (await repository.GetUploadLineIdsWithErrorsAsync(upload.UploadDeliveryId, true, CancellationToken.None)).OrderBy(x => x));
        Assert.Empty(await repository.GetUploadLineIdsWithErrorsAsync(cleanUpload.UploadDeliveryId, false, CancellationToken.None));
        Assert.True(await repository.UploadHasErrors(upload.UploadDeliveryId));
        Assert.False(await repository.UploadHasErrors(cleanUpload.UploadDeliveryId));
        Assert.False(await repository.UploadHasErrors(long.MaxValue));

        var error = await repository.GetUploadLineWithErrorAsync(validation.UploadLineId, CancellationToken.None);
        Assert.Equal("ORG,BAD-1", error.LineText);
        Assert.Equal("validation error", error.ErrorText);
        Assert.Equal("registration text", error.RegistrationTxt);
        await Assert.ThrowsAsync<InvalidOperationException>(() => repository.GetUploadLineWithErrorAsync(long.MaxValue, CancellationToken.None));
    }

    [Theory]
    [InlineData(OrganizationTypes.BCGov, false, true)]
    [InlineData(OrganizationTypes.Platform, true, true)]
    [InlineData(OrganizationTypes.Platform, false, false)]
    [InlineData(OrganizationTypes.LG, false, false)]
    public async Task GetRentalListingUploadWithErrors_ScopeToTheCurrentUsersOrganizationUnlessBcGov(
        string userOrganizationType, bool userIsUploadOwner, bool expectsFailingUploads)
    {
        var owner = AddPlatform();
        var other = AddPlatform();
        var failing = AddUploadWithLine(owner, isValidationFailure: true);
        var systemFailing = AddUploadWithLine(owner, isSystemFailure: true);
        var clean = AddUploadWithLine(owner);
        CurrentUser.OrganizationType = userOrganizationType;
        CurrentUser.OrganizationId = userIsUploadOwner ? owner.OrganizationId : other.OrganizationId;

        await using var context = CreateDbContext();
        var repository = CreateRepository(context);

        var validationFailure = await repository.GetRentalListingUploadWithErrorsAsync(failing.UploadDeliveryId, CancellationToken.None);
        var systemFailure = await repository.GetRentalListingUploadWithErrorsAsync(systemFailing.UploadDeliveryId, CancellationToken.None);

        if (expectsFailingUploads)
        {
            Assert.Equal(failing.UploadDeliveryId, validationFailure?.UploadDeliveryId);
            Assert.Equal(systemFailing.UploadDeliveryId, systemFailure?.UploadDeliveryId);
        }
        else
        {
            Assert.Null(validationFailure);
            Assert.Null(systemFailure);
        }
        Assert.Null(await repository.GetRentalListingUploadWithErrorsAsync(clean.UploadDeliveryId, CancellationToken.None));
        Assert.Null(await repository.GetRentalListingUploadWithErrorsAsync(long.MaxValue, CancellationToken.None));
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Theory]
    [InlineData(OrganizationTypes.BCGov, true)]
    [InlineData(OrganizationTypes.BCGov, false)]
    [InlineData(OrganizationTypes.Platform, true)]
    [InlineData(OrganizationTypes.Platform, false)]
    [InlineData(OrganizationTypes.LG, false)]
    public async Task GetUploadDelivery_ScopeToTheCurrentUsersOrganizationUnlessBcGov(
        string userOrganizationType, bool userIsUploadOwner)
    {
        var owner = AddPlatform();
        var other = AddPlatform();
        var upload = AddUploadWithLine(owner);
        CurrentUser.OrganizationType = userOrganizationType;
        CurrentUser.OrganizationId = userIsUploadOwner ? owner.OrganizationId : other.OrganizationId;

        await using var context = CreateDbContext();
        var repository = CreateRepository(context);

        var actual = await repository.GetUploadDeliveryAsync(upload.UploadDeliveryId, CancellationToken.None);

        if (userOrganizationType == OrganizationTypes.BCGov || userIsUploadOwner)
        {
            Assert.NotNull(actual);
            Assert.Equal(upload.UploadDeliveryId, actual.UploadDeliveryId);
            Assert.Equal(upload.SourceHashDsc, actual.SourceHashDsc);
        }
        else
        {
            Assert.Null(actual);
        }
        Assert.Null(await repository.GetUploadDeliveryAsync(long.MaxValue, CancellationToken.None));
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task GetRentalListingUpload_ReadTheHistoryViewRowOrNull()
    {
        var platform = AddPlatform();
        var user = await RepositoryTestData.AddUserAsync(DbContext);
        DbContext.SaveChanges();
        var upload = AddUploadWithLine(platform, period: new DateOnly(2025, 5, 1), uploadUserGuid: user.UserGuid,
            isValidationFailure: true);
        var withoutLines = RepositoryTestData.AddUploadDelivery(DbContext, platform, uploadUserGuid: user.UserGuid);
        DbContext.SaveChanges();

        await using var context = CreateDbContext();
        var repository = CreateRepository(context);

        var actual = await repository.GetRentalListingUpload(upload.UploadDeliveryId);

        Assert.NotNull(actual);
        Assert.Equal(upload.UploadDeliveryId, actual.UploadDeliveryId);
        Assert.Equal(UploadDeliveryTypes.ListingData, actual.UploadDeliveryType);
        Assert.Equal(new DateOnly(2025, 5, 1), actual.ReportPeriodYm);
        Assert.Equal(platform.OrganizationId, actual.ProvidingOrganizationId);
        Assert.Equal(platform.OrganizationNm, actual.OrganizationNm);
        Assert.Equal("Given", actual.GivenNm);
        Assert.Equal("Family", actual.FamilyNm);
        Assert.Null(await repository.GetRentalListingUpload(withoutLines.UploadDeliveryId));
        Assert.Null(await repository.GetRentalListingUpload(long.MaxValue));
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task GetUploadHistory_ScopeByUserOrganizationTypeAndReportTypes()
    {
        var platform = AddPlatform();
        var otherPlatform = AddPlatform();
        var lg = RepositoryTestData.AddOrganization(DbContext, OrganizationTypes.LG);
        var user = await RepositoryTestData.AddUserAsync(DbContext);
        DbContext.SaveChanges();
        var listing = AddUploadWithLine(platform, UploadDeliveryTypes.ListingData, new DateOnly(2025, 1, 1), uploadUserGuid: user.UserGuid);
        var registration = AddUploadWithLine(platform, UploadDeliveryTypes.RegistrationData, new DateOnly(2025, 1, 1),
            uploadUserGuid: user.UserGuid, registrationStatus: UploadStatus.Processed);
        var registrationNotApplicable = AddUploadWithLine(platform, UploadDeliveryTypes.RegistrationData, new DateOnly(2025, 2, 1),
            uploadUserGuid: user.UserGuid);
        var otherListing = AddUploadWithLine(otherPlatform, UploadDeliveryTypes.ListingData, new DateOnly(2025, 1, 1), uploadUserGuid: user.UserGuid);
        var lgLicence = AddUploadWithLine(lg, UploadDeliveryTypes.LicenceData, uploadUserGuid: user.UserGuid);
        var platformLicence = AddUploadWithLine(platform, UploadDeliveryTypes.LicenceData, uploadUserGuid: user.UserGuid);
        var noLines = RepositoryTestData.AddUploadDelivery(DbContext, platform, uploadUserGuid: user.UserGuid);
        DbContext.SaveChanges();

        async Task<long[]> HistoryAsync(string organizationType, long organizationId, long? orgId, params string[] reportTypes)
        {
            CurrentUser.OrganizationType = organizationType;
            CurrentUser.OrganizationId = organizationId;
            await using var context = CreateDbContext();
            var page = await CreateRepository(context).GetUploadHistoryAsync(orgId, 0, 1, "UploadDeliveryId", "asc", reportTypes, CancellationToken.None);
            Assert.Equal(page.SourceList.Count(), page.PageInfo.ItemCount);
            return page.SourceList.Select(x => x.UploadDeliveryId).ToArray();
        }

        // Platform users see only their own organization, so asking for another one returns nothing.
        Assert.Equal(
            new[] { listing, registration, registrationNotApplicable, platformLicence }.Select(x => x.UploadDeliveryId).OrderBy(x => x),
            await HistoryAsync(OrganizationTypes.Platform, platform.OrganizationId, null));
        Assert.Empty(await HistoryAsync(OrganizationTypes.Platform, platform.OrganizationId, otherPlatform.OrganizationId));
        Assert.Equal(new[] { listing.UploadDeliveryId },
            await HistoryAsync(OrganizationTypes.Platform, platform.OrganizationId, null, UploadDeliveryTypes.ListingData));
        // Registration history leaves out uploads that need no registration validation.
        Assert.Equal(new[] { registration.UploadDeliveryId },
            await HistoryAsync(OrganizationTypes.Platform, platform.OrganizationId, null, UploadDeliveryTypes.RegistrationData));

        // BC government users see every organization and can narrow to one.
        Assert.Equal(new[] { otherListing.UploadDeliveryId },
            await HistoryAsync(OrganizationTypes.BCGov, 0, otherPlatform.OrganizationId));
        Assert.Equal(new[] { lgLicence.UploadDeliveryId },
            await HistoryAsync(OrganizationTypes.BCGov, 0, lg.OrganizationId, UploadDeliveryTypes.LicenceData));
        var allListings = await HistoryAsync(OrganizationTypes.BCGov, 0, null, UploadDeliveryTypes.ListingData);
        Assert.Contains(listing.UploadDeliveryId, allListings);
        Assert.Contains(otherListing.UploadDeliveryId, allListings);

        // Local governments see all organizations, except that licence history is limited to their own.
        Assert.Equal(new[] { listing.UploadDeliveryId },
            await HistoryAsync(OrganizationTypes.LG, lg.OrganizationId, platform.OrganizationId, UploadDeliveryTypes.ListingData));
        Assert.Equal(new[] { lgLicence.UploadDeliveryId },
            await HistoryAsync(OrganizationTypes.LG, lg.OrganizationId, null, UploadDeliveryTypes.LicenceData));
        Assert.Empty(await HistoryAsync(OrganizationTypes.LG, lg.OrganizationId, platform.OrganizationId, UploadDeliveryTypes.LicenceData));

        // Uploads without lines or an uploading user are not part of the history view.
        Assert.DoesNotContain(noLines.UploadDeliveryId,
            await HistoryAsync(OrganizationTypes.Platform, platform.OrganizationId, null));
    }

    [Fact]
    public async Task GetUploadHistory_PageAndSortAndCountTheMatchingRows()
    {
        var platform = AddPlatform();
        var user = await RepositoryTestData.AddUserAsync(DbContext);
        DbContext.SaveChanges();
        var uploads = Enumerable.Range(1, 5)
            .Select(month => AddUploadWithLine(platform, period: new DateOnly(2025, month, 1), uploadUserGuid: user.UserGuid))
            .ToList();
        CurrentUser.OrganizationType = OrganizationTypes.Platform;
        CurrentUser.OrganizationId = platform.OrganizationId;

        await using var context = CreateDbContext();
        var repository = CreateRepository(context);

        var pageTwo = await repository.GetUploadHistoryAsync(null, 2, 2, "UploadDeliveryId", "asc", Array.Empty<string>(), CancellationToken.None);
        var descending = await repository.GetUploadHistoryAsync(null, 0, 1, "UploadDeliveryId", "desc", Array.Empty<string>(), CancellationToken.None);

        Assert.Equal(5, pageTwo.PageInfo.TotalCount);
        Assert.Equal(2, pageTwo.PageInfo.PageNumber);
        Assert.Equal(2, pageTwo.PageInfo.PageSize);
        Assert.Equal(uploads.Skip(2).Take(2).Select(x => x.UploadDeliveryId), pageTwo.SourceList.Select(x => x.UploadDeliveryId));
        Assert.Equal(uploads.Select(x => x.UploadDeliveryId).OrderByDescending(x => x),
            descending.SourceList.Select(x => x.UploadDeliveryId));
        var row = pageTwo.SourceList.First();
        Assert.Equal("2025-03", row.ReportPeriodYM);
        Assert.Equal(platform.OrganizationNm, row.OrganizationNm);
        Assert.Equal(platform.OrganizationId, row.ProvidingOrganizationId);
        Assert.Equal("Given", row.GivenNm);
        Assert.Equal("Family", row.FamilyNm);
    }
}
