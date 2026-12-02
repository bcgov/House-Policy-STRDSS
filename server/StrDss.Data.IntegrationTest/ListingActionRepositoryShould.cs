using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using StrDss.Common;
using StrDss.Data.Entities;
using StrDss.Data.Repositories;
using Xunit;

namespace StrDss.Data.IntegrationTest;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public class ListingActionRepositoryShould : DatabaseTestBase
{
    public ListingActionRepositoryShould(PostgresFixture fixture) : base(fixture)
    {
    }

    private ListingActionRepository CreateRepository(DssDbContext context) =>
        new(context, CurrentUser, NullLogger<StrDssLogger>.Instance);

    private DssRentalListing AddSavedListing()
    {
        var platform = RepositoryTestData.AddOrganization(DbContext, OrganizationTypes.Platform);
        var listing = RepositoryTestData.AddListing(DbContext, platform);
        DbContext.SaveChanges();
        return listing;
    }

    private DssEmailMessage AddSavedEmail(DssRentalListing listing)
    {
        var email = new DssEmailMessage
        {
            EmailMessageType = EmailMessageTypes.TakedownRequest,
            MessageDeliveryDtm = DateTime.UtcNow,
            MessageTemplateDsc = "test template",
            ConcernedWithRentalListingId = listing.RentalListingId
        };
        DbContext.DssEmailMessages.Add(email);
        DbContext.SaveChanges();
        return email;
    }

    [Fact]
    public async Task AddAction_PersistTheActionOnSaveOnly()
    {
        var listing = AddSavedListing();
        var actionDtm = new DateTime(2025, 3, 14, 15, 9, 26, DateTimeKind.Utc);

        await using (var context = CreateDbContext())
        {
            await CreateRepository(context).AddActionAsync(new DssRentalListingAction
            {
                RentalListingId = listing.RentalListingId,
                ListingActionType = ListingActionTypes.NoticeOfTakedown,
                ActionDtm = actionDtm,
                ActionShortNm = "Notice",
                ActionLongNm = "Notice of takedown sent",
                TakedownReason = "Not registered"
            }, CancellationToken.None);

            Assert.False(await DbContext.DssRentalListingActions.AnyAsync(x => x.RentalListingId == listing.RentalListingId));
            context.SaveChanges();
        }

        var saved = await DbContext.DssRentalListingActions.AsNoTracking()
            .SingleAsync(x => x.RentalListingId == listing.RentalListingId);
        Assert.Equal(ListingActionTypes.NoticeOfTakedown, saved.ListingActionType);
        Assert.Equal(actionDtm, saved.ActionDtm.ToUniversalTime());
        Assert.Equal("Notice", saved.ActionShortNm);
        Assert.Equal("Notice of takedown sent", saved.ActionLongNm);
        Assert.Equal("Not registered", saved.TakedownReason);
        Assert.Null(saved.SourceEmailMessageId);
    }

    [Fact]
    public async Task ActionExistsForEmail_MatchOnlyTheSourceEmail()
    {
        var listing = AddSavedListing();
        var sourceEmail = AddSavedEmail(listing);
        var unrelatedEmail = AddSavedEmail(listing);
        DbContext.DssRentalListingActions.Add(new DssRentalListingAction
        {
            RentalListingId = listing.RentalListingId,
            ListingActionType = ListingActionTypes.TakedownRequest,
            ActionDtm = DateTime.UtcNow,
            ActionShortNm = "Request",
            ActionLongNm = "Takedown requested",
            SourceEmailMessageId = sourceEmail.EmailMessageId
        });
        DbContext.DssRentalListingActions.Add(new DssRentalListingAction
        {
            RentalListingId = listing.RentalListingId,
            ListingActionType = ListingActionTypes.TakedownRequest,
            ActionDtm = DateTime.UtcNow,
            ActionShortNm = "Request",
            ActionLongNm = "Action without an email"
        });
        DbContext.SaveChanges();

        await using var context = CreateDbContext();
        var repository = CreateRepository(context);

        Assert.True(await repository.ActionExistsForEmailAsync(sourceEmail.EmailMessageId, CancellationToken.None));
        Assert.False(await repository.ActionExistsForEmailAsync(unrelatedEmail.EmailMessageId, CancellationToken.None));
        Assert.False(await repository.ActionExistsForEmailAsync(long.MaxValue, CancellationToken.None));
    }
}
