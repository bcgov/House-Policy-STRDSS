using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using StrDss.Common;
using StrDss.Data.Entities;
using StrDss.Data.Repositories;
using Xunit;

namespace StrDss.Data.IntegrationTest;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public class EmailMessageRepositoryShould : DatabaseTestBase
{
    public EmailMessageRepositoryShould(PostgresFixture fixture) : base(fixture)
    {
    }

    private EmailMessageRepository CreateRepository(DssDbContext context) =>
        new(context, CurrentUser, NullLogger<StrDssLogger>.Instance);

    private static DssEmailMessage NewEmail(string type, DssOrganization? requestingOrganization = null) => new()
    {
        EmailMessageType = type,
        MessageDeliveryDtm = DateTime.UtcNow,
        MessageTemplateDsc = "test template",
        RequestingOrganization = requestingOrganization,
        HostEmailAddressDsc = "host@example.test"
    };

    [Fact]
    public async Task AddEmailMessage_PersistTheMessageOnSaveOnly()
    {
        var platform = RepositoryTestData.AddOrganization(DbContext, OrganizationTypes.Platform);
        DbContext.SaveChanges();
        var message = NewEmail(EmailMessageTypes.NoticeOfTakedown);
        message.RequestingOrganizationId = platform.OrganizationId;
        message.CcEmailAddressDsc = "cc@example.test";
        message.CustomDetailTxt = "custom detail";

        await using (var context = CreateDbContext())
        {
            await CreateRepository(context).AddEmailMessageAsync(message, CancellationToken.None);

            Assert.False(await DbContext.DssEmailMessages.AnyAsync(x => x.CustomDetailTxt == "custom detail"));
            context.SaveChanges();
        }

        var saved = await DbContext.DssEmailMessages.AsNoTracking()
            .SingleAsync(x => x.CustomDetailTxt == "custom detail");
        Assert.Equal(message.EmailMessageId, saved.EmailMessageId);
        Assert.True(saved.EmailMessageId > 0);
        Assert.Equal(EmailMessageTypes.NoticeOfTakedown, saved.EmailMessageType);
        Assert.Equal(platform.OrganizationId, saved.RequestingOrganizationId);
        Assert.Equal("host@example.test", saved.HostEmailAddressDsc);
        Assert.Equal("cc@example.test", saved.CcEmailAddressDsc);
    }

    [Fact]
    public async Task GetTakedownRequestEmailsToBatch_ReturnOnlyUnbatchedTakedownRequests()
    {
        var platform = RepositoryTestData.AddOrganization(DbContext, OrganizationTypes.Platform);
        DbContext.SaveChanges();

        // Start from a known state so the assertions cover exactly the rows below.
        await DbContext.DssEmailMessages
            .Where(x => x.EmailMessageType == EmailMessageTypes.TakedownRequest && x.BatchingEmailMessageId == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.EmailMessageType, EmailMessageTypes.CompletedTakedown));

        var batch = NewEmail(EmailMessageTypes.BatchTakedownRequest, platform);
        DbContext.DssEmailMessages.Add(batch);
        DbContext.SaveChanges();

        var pendingWithOrg = NewEmail(EmailMessageTypes.TakedownRequest, platform);
        var pendingWithoutOrg = NewEmail(EmailMessageTypes.TakedownRequest);
        var alreadyBatched = NewEmail(EmailMessageTypes.TakedownRequest, platform);
        alreadyBatched.BatchingEmailMessageId = batch.EmailMessageId;
        var otherType = NewEmail(EmailMessageTypes.NoticeOfTakedown, platform);
        DbContext.DssEmailMessages.AddRange(pendingWithOrg, pendingWithoutOrg, alreadyBatched, otherType);
        DbContext.SaveChanges();

        await using var context = CreateDbContext();
        var actual = await CreateRepository(context).GetTakedownRequestEmailsToBatch();

        Assert.Equal(
            new[] { pendingWithOrg.EmailMessageId, pendingWithoutOrg.EmailMessageId }.OrderBy(x => x),
            actual.Select(x => x.EmailMessageId).OrderBy(x => x));
        var withOrg = actual.Single(x => x.EmailMessageId == pendingWithOrg.EmailMessageId);
        Assert.NotNull(withOrg.RequestingOrganization);
        Assert.Equal(platform.OrganizationId, withOrg.RequestingOrganization.OrganizationId);
        Assert.Null(actual.Single(x => x.EmailMessageId == pendingWithoutOrg.EmailMessageId).RequestingOrganization);
        // The results are tracked entities because the batching job updates them afterwards.
        Assert.All(actual, x => Assert.Equal(EntityState.Unchanged, context.Entry(x).State));
    }

    [Fact]
    public async Task GetTakedownRequestEmailsToBatch_ReturnEmptyWhenNothingIsPending()
    {
        await DbContext.DssEmailMessages
            .Where(x => x.EmailMessageType == EmailMessageTypes.TakedownRequest && x.BatchingEmailMessageId == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.EmailMessageType, EmailMessageTypes.CompletedTakedown));

        await using var context = CreateDbContext();
        Assert.Empty(await CreateRepository(context).GetTakedownRequestEmailsToBatch());
    }
}
