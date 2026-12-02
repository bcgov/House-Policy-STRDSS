using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using StrDss.Common;
using StrDss.Data.Entities;
using StrDss.Data.Repositories;
using StrDss.Model.UserDtos;
using Xunit;

namespace StrDss.Data.IntegrationTest;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public class UserRepositoryShould : DatabaseTestBase
{
    public UserRepositoryShould(PostgresFixture fixture) : base(fixture)
    {
    }

    [Theory]
    [InlineData("Guid", true, true)]
    [InlineData("DisplayName", true, true)]
    [InlineData("CurrentUserGuid", true, true)]
    [InlineData("CurrentUserExternalIdentity", true, true)]
    [InlineData("Guid", false, true)]
    [InlineData("DisplayName", false, true)]
    [InlineData("CurrentUserGuid", false, true)]
    [InlineData("CurrentUserExternalIdentity", false, true)]
    [InlineData("Guid", true, false)]
    [InlineData("DisplayName", true, false)]
    [InlineData("CurrentUserGuid", true, false)]
    [InlineData("CurrentUserExternalIdentity", true, false)]
    public async Task GetUserAndPermissions_ProjectOnlyRequiredFields(string lookup, bool hasOrganization, bool hasRoles)
    {
        var userId = await DbContext.DssUserIdentities
            .Where(x => x.RepresentedByOrganizationId != null
                && x.DssUserRoleAssignments.Any(role => role.UserRoleCdNavigation.DssUserRolePrivileges.Any()))
            .OrderBy(x => x.UserIdentityId)
            .Select(x => x.UserIdentityId)
            .FirstAsync();

        var externalIdentity = $"projection_test_{Guid.NewGuid():N}";
        await DbContext.DssUserIdentities.Where(x => x.UserIdentityId == userId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.ExternalIdentityCd, externalIdentity));

        if (!hasOrganization)
        {
            await DbContext.DssUserIdentities.Where(x => x.UserIdentityId == userId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.RepresentedByOrganizationId, (long?)null));
        }

        if (!hasRoles)
        {
            await DbContext.DssUserRoleAssignments.Where(x => x.UserIdentityId == userId).ExecuteDeleteAsync();
        }

        var entity = await DbContext.DssUserIdentities.AsNoTracking()
            .Include(x => x.RepresentedByOrganization)
            .FirstAsync(x => x.UserIdentityId == userId);
        var expectedUser = new UserDto(entity);
        var expectedRoleCds = await DbContext.DssUserRoleAssignments
            .Where(x => x.UserIdentityId == userId)
            .Select(x => x.UserRoleCd)
            .ToListAsync();
        var expectedPermissions = await DbContext.DssUserRoleAssignments
            .Where(x => x.UserIdentityId == userId)
            .SelectMany(x => x.UserRoleCdNavigation.DssUserRolePrivileges)
            .Select(x => x.UserPrivilegeCd)
            .Distinct()
            .ToListAsync();

        CurrentUser.IsBcServicesCard = lookup == "CurrentUserExternalIdentity";
        CurrentUser.UserGuid = CurrentUser.IsBcServicesCard ? Guid.NewGuid() : entity.UserGuid;
        CurrentUser.ExternalIdentityCd = externalIdentity;

        var interceptor = new QueryCaptureInterceptor();
        await using var context = CreateDbContext(interceptor);
        var repository = new UserRepository(context, CurrentUser, NullLogger<StrDssLogger>.Instance);

        var (user, permissions) = await LookupAsync(repository, lookup, entity.UserGuid, entity.DisplayNm);

        Assert.NotNull(user);
        AssertScalarPropertiesEqual(expectedUser, user);
        Assert.Equal(expectedRoleCds.OrderBy(x => x), user.RoleCds.OrderBy(x => x));
        Assert.Equal(expectedPermissions.OrderBy(x => x), permissions.OrderBy(x => x));
        Assert.Equal(permissions.Count, permissions.Distinct().Count());
        if (hasRoles)
        {
            Assert.NotEmpty(user.RoleCds);
            Assert.NotEmpty(permissions);
        }
        else
        {
            Assert.Empty(user.RoleCds);
            Assert.Empty(permissions);
        }

        if (hasOrganization)
        {
            Assert.NotNull(user.RepresentedByOrganization);
            AssertScalarPropertiesEqual(expectedUser.RepresentedByOrganization!, user.RepresentedByOrganization);
            Assert.Null(user.RepresentedByOrganization.AreaGeometry);
            Assert.Empty(user.RepresentedByOrganization.ContactPeople);
        }
        else
        {
            Assert.Null(user.RepresentedByOrganization);
        }

        Assert.Equal(2, interceptor.Commands.Count);
        var userSql = interceptor.Commands[0].ToLowerInvariant();
        Assert.DoesNotContain("area_geometry", userSql);
        Assert.DoesNotContain("source_attributes_json", userSql);
        Assert.Contains("dss_user_role_assignment", userSql);
        Assert.Contains("user_role_cd", userSql);
        Assert.DoesNotContain("dss_user_role_privilege", userSql);
        Assert.DoesNotContain("dss_organization_contact_person", userSql);
        Assert.Contains("dss_user_role_assignment", interceptor.Commands[1].ToLowerInvariant());
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Theory]
    [InlineData("Guid")]
    [InlineData("DisplayName")]
    [InlineData("CurrentUserGuid")]
    [InlineData("CurrentUserExternalIdentity")]
    public async Task GetUserAndPermissions_ReturnNullWithoutQueryingPermissionsWhenUserMissing(string lookup)
    {
        var guid = Guid.NewGuid();
        CurrentUser.UserGuid = guid;
        CurrentUser.IsBcServicesCard = lookup == "CurrentUserExternalIdentity";
        CurrentUser.ExternalIdentityCd = $"missing_{guid:N}";

        var interceptor = new QueryCaptureInterceptor();
        await using var context = CreateDbContext(interceptor);
        var repository = new UserRepository(context, CurrentUser, NullLogger<StrDssLogger>.Instance);

        var (user, permissions) = await LookupAsync(repository, lookup, guid, $"missing_{guid:N}");

        Assert.Null(user);
        Assert.Empty(permissions);
        Assert.Single(interceptor.Commands);
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task UserLists_ApplyStatusSearchOrganizationAndPagingInTheDatabase()
    {
        var viewUser = await DbContext.DssUserIdentityViews
            .Where(x => x.RepresentedByOrganizationId != null && x.GivenNm != null)
            .OrderBy(x => x.UserIdentityId).FirstAsync();
        var repository = CreateRepository(DbContext);

        var all = await repository.GetUserListAsync("All", "", null, 0, 1, "UserIdentityId", "asc", CancellationToken.None);
        var filtered = await repository.GetUserListAsync(viewUser.AccessRequestStatusCd!, viewUser.GivenNm!,
            viewUser.RepresentedByOrganizationId, 10, 1, "UserIdentityId", "asc", CancellationToken.None);

        Assert.Equal(await DbContext.DssUserIdentityViews.CountAsync(), all.PageInfo.TotalCount);
        Assert.Contains(all.SourceList, x => x.UserIdentityId == viewUser.UserIdentityId);
        Assert.All(filtered.SourceList, x =>
            Assert.Equal(viewUser.AccessRequestStatusCd, x.AccessRequestStatusCd));
        Assert.Contains(filtered.SourceList, x => x.UserIdentityId == viewUser.UserIdentityId);
        Assert.True(filtered.PageInfo.ItemCount <= 10);
    }

    [Fact]
    public async Task UserReads_ReturnProjectedUsersForIdGuidAndCurrentIdentity()
    {
        var entity = await DbContext.DssUserIdentities.AsNoTracking()
            .OrderBy(x => x.UserIdentityId).FirstAsync();
        var expected = new UserDto(entity);
        var repository = CreateRepository(DbContext);

        AssertUserEqual(expected, await repository.GetUserByIdAsync(entity.UserIdentityId, CancellationToken.None));
        AssertUserEqual(expected, await repository.GetUserByGuidAsync(entity.UserGuid, CancellationToken.None));
        CurrentUser.IsBcServicesCard = false;
        CurrentUser.UserGuid = entity.UserGuid;
        AssertUserEqual(expected, await repository.GetUserByCurrentUserAsync(CancellationToken.None));

        var externalIdentity = $"user_read_{Guid.NewGuid():N}";
        await DbContext.DssUserIdentities.Where(x => x.UserIdentityId == entity.UserIdentityId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.ExternalIdentityCd, externalIdentity));
        expected = new UserDto(await DbContext.DssUserIdentities.AsNoTracking()
            .SingleAsync(x => x.UserIdentityId == entity.UserIdentityId));
        CurrentUser.IsBcServicesCard = true;
        CurrentUser.ExternalIdentityCd = externalIdentity;
        AssertUserEqual(expected, await repository.GetUserByCurrentUserAsync(CancellationToken.None));
        Assert.Null(await repository.GetUserByIdAsync(long.MaxValue, CancellationToken.None));
        Assert.Null(await repository.GetUserByGuidAsync(Guid.NewGuid(), CancellationToken.None));
    }

    [Fact]
    public async Task GetUserById_ReturnsAccessGrantedTimestampFromEmailMessage()
    {
        var userId = await DbContext.DssUserIdentities.Select(x => x.UserIdentityId).FirstAsync();
        var grantedMessage = new DssEmailMessage
        {
            EmailMessageType = EmailMessageTypes.AccessGranted,
            AffectedByUserIdentityId = userId,
            MessageDeliveryDtm = DateTime.UtcNow,
            MessageTemplateDsc = "Integration test",
            IsSubmitterCcRequired = false,
            UpdDtm = DateTime.UtcNow
        };
        await DbContext.DssEmailMessages.AddAsync(grantedMessage);
        await DbContext.SaveChangesAsync();
        DbContext.ChangeTracker.Clear();
        var expectedAccessGrantedDtm = await DbContext.DssEmailMessages
            .Where(x => x.EmailMessageId == grantedMessage.EmailMessageId)
            .Select(x => x.UpdDtm).SingleAsync();
        var repository = CreateRepository(DbContext);

        var user = await repository.GetUserByIdAsync(userId, CancellationToken.None);

        Assert.NotNull(user);
        Assert.Equal(expectedAccessGrantedDtm, user.AccessGrantedDtm);
    }

    [Fact]
    public async Task AdminStatusAndApsReads_QueryDatabaseRows()
    {
        var repository = CreateRepository(DbContext);
        var expectedAdminIds = await DbContext.DssUserRoleAssignments
            .Where(x => x.UserRoleCd == Roles.CeuAdmin && x.UserIdentity.IsEnabled)
            .Select(x => x.UserIdentityId).OrderBy(x => x).ToListAsync();
        var statuses = await repository.GetAccessRequestStatusesAsync(CancellationToken.None);

        Assert.Equal(expectedAdminIds, (await repository.GetAdminUsersAsync(CancellationToken.None)).Select(x => x.UserIdentityId).OrderBy(x => x));
        Assert.Equal(await DbContext.DssAccessRequestStatuses.CountAsync(), statuses.Count);
        var displayName = await DbContext.DssUserIdentities.Select(x => x.DisplayNm).FirstAsync();
        Assert.True(await repository.ApsUserExistsAsync(displayName, CancellationToken.None));
        Assert.False(await repository.ApsUserExistsAsync($"missing_{Guid.NewGuid():N}", CancellationToken.None));
    }

    [Fact]
    public async Task CreateUser_PersistsDtoValues()
    {
        await ResetUserIdentitySequenceAsync();
        var organizationId = await DbContext.DssOrganizations.Select(x => x.OrganizationId).FirstAsync();
        var dto = new UserCreateDto
        {
            UserGuid = Guid.NewGuid(), ExternalIdentityCd = $"create_{Guid.NewGuid():N}", DisplayNm = "Created user",
            IdentityProviderNm = "idir", IsEnabled = true, AccessRequestStatusCd = "Approved",
            AccessRequestDtm = DateTime.UtcNow, AccessRequestJustificationTxt = "Integration test", GivenNm = "Created",
            FamilyNm = "User", EmailAddressDsc = "created@example.test", BusinessNm = "Test business",
            TermsAcceptanceDtm = DateTime.UtcNow, RepresentedByOrganizationId = organizationId
        };
        var repository = CreateRepository(DbContext);

        await repository.CreateUserAsync(dto, CancellationToken.None);
        await DbContext.SaveChangesAsync();
        DbContext.ChangeTracker.Clear();

        var persisted = await DbContext.DssUserIdentities.SingleAsync(x => x.UserGuid == dto.UserGuid);
        Assert.Equal(dto.DisplayNm, persisted.DisplayNm);
        Assert.Equal(dto.ExternalIdentityCd, persisted.ExternalIdentityCd);
        Assert.Equal(dto.RepresentedByOrganizationId, persisted.RepresentedByOrganizationId);
    }

    [Fact]
    public async Task UserWorkflowUpdates_PersistAllPublicMutationMethods()
    {
        var entity = await DbContext.DssUserIdentities.OrderBy(x => x.UserIdentityId).FirstAsync();
        var organizationId = await DbContext.DssOrganizations.Select(x => x.OrganizationId).FirstAsync();
        var roles = await DbContext.DssUserRoles.Select(x => x.UserRoleCd).Take(3).ToListAsync();
        var timestamp = DateTime.UtcNow;
        var repository = CreateRepository(DbContext);
        var fullUpdate = await repository.GetUserByIdAsync(entity.UserIdentityId, CancellationToken.None);
        Assert.NotNull(fullUpdate);
        fullUpdate.DisplayNm = "Fully updated user";
        fullUpdate.GivenNm = "Updated";
        fullUpdate.FamilyNm = "Person";
        fullUpdate.EmailAddressDsc = "updated@example.test";
        fullUpdate.IsEnabled = false;
        fullUpdate.RepresentedByOrganizationId = organizationId;
        fullUpdate.UpdDtm = timestamp;
        await repository.UpdateUserAsync(fullUpdate, CancellationToken.None);
        await DbContext.SaveChangesAsync();
        DbContext.ChangeTracker.Clear();

        await repository.UpdateUserAsync(new UserUpdateDto
        {
            UserIdentityId = entity.UserIdentityId, RepresentedByOrganizationId = organizationId,
            IsEnabled = true, UpdDtm = timestamp.AddMinutes(1), RoleCds = [roles[0], roles[0], roles[1]]
        }, CancellationToken.None);
        await DbContext.SaveChangesAsync();

        await repository.DenyAccessRequestAsync(new AccessRequestDenyDto { UserIdentityId = entity.UserIdentityId, UpdDtm = timestamp.AddMinutes(2) }, CancellationToken.None);
        await DbContext.SaveChangesAsync();
        await repository.ApproveAccessRequestAsync(new AccessRequestApproveDto
        {
            UserIdentityId = entity.UserIdentityId, RepresentedByOrganizationId = organizationId, IsEnabled = true,
            UpdDtm = timestamp.AddMinutes(3)
        }, roles[2], CancellationToken.None);
        await DbContext.SaveChangesAsync();
        await repository.UpdateIsEnabledAsync(new UpdateIsEnabledDto { UserIdentityId = entity.UserIdentityId, IsEnabled = false, UpdDtm = timestamp.AddMinutes(4) }, CancellationToken.None);
        await repository.UpdateUserNamesAsync(entity.UserIdentityId, "Final", "Name");
        CurrentUser.Id = entity.UserIdentityId;
        await repository.AcceptTermsConditionsAsync(CancellationToken.None);
        await DbContext.SaveChangesAsync();
        DbContext.ChangeTracker.Clear();

        var persisted = await DbContext.DssUserIdentities.Include(x => x.DssUserRoleAssignments)
            .SingleAsync(x => x.UserIdentityId == entity.UserIdentityId);
        Assert.Equal("Final", persisted.GivenNm);
        Assert.Equal("Name", persisted.FamilyNm);
        Assert.False(persisted.IsEnabled);
        Assert.Equal("Approved", persisted.AccessRequestStatusCd);
        Assert.Equal(organizationId, persisted.RepresentedByOrganizationId);
        Assert.NotNull(persisted.TermsAcceptanceDtm);
        Assert.Equal(new[] { roles[0], roles[1], roles[2] }.OrderBy(x => x),
            persisted.DssUserRoleAssignments.Select(x => x.UserRoleCd).Distinct().OrderBy(x => x));
    }

    [Fact]
    public async Task CreateApsUser_PersistsIdentityRolesAndExistence()
    {
        await ResetUserIdentitySequenceAsync();
        var organizationId = await DbContext.DssOrganizations.Select(x => x.OrganizationId).FirstAsync();
        var role = await DbContext.DssUserRoles.Select(x => x.UserRoleCd).FirstAsync();
        var dto = new ApsUserCreateDto
        {
            DisplayNm = $"aps_{Guid.NewGuid():N}"[..25], GivenNm = "Aps", FamilyNm = "Ignored family",
            EmailAddressDsc = "aps@example.test", RepresentedByOrganizationId = organizationId, RoleCds = [role, role]
        };
        var repository = CreateRepository(DbContext);

        var created = await repository.CreateApsUserAsync(dto, CancellationToken.None);
        await DbContext.SaveChangesAsync();
        DbContext.ChangeTracker.Clear();

        var persisted = await DbContext.DssUserIdentities.Include(x => x.DssUserRoleAssignments)
            .SingleAsync(x => x.UserIdentityId == created.UserIdentityId);
        Assert.Equal(dto.DisplayNm, persisted.DisplayNm);
        Assert.Equal(dto.DisplayNm, persisted.FamilyNm);
        Assert.Single(persisted.DssUserRoleAssignments);
        Assert.True(await repository.ApsUserExistsAsync(dto.DisplayNm, CancellationToken.None));
    }

    private static Task<(UserDto? user, List<string> permissions)> LookupAsync(
        UserRepository repository, string lookup, Guid guid, string displayName)
    {
        return lookup switch
        {
            "Guid" => repository.GetUserAndPermissionsByGuidAsync(guid),
            "DisplayName" => repository.GetUserAndPermissionsByDisplayNameAsync(displayName),
            "CurrentUserGuid" or "CurrentUserExternalIdentity" => repository.GetUserAndPermissionsByCurrentUserAsync(),
            _ => throw new ArgumentOutOfRangeException(nameof(lookup))
        };
    }

    private UserRepository CreateRepository(DssDbContext context) =>
        new(context, CurrentUser, NullLogger<StrDssLogger>.Instance);

    private Task ResetUserIdentitySequenceAsync() => DbContext.Database.ExecuteSqlRawAsync(
        "SELECT setval('public.dss_user_identity_user_identity_id_seq', (SELECT MAX(user_identity_id) FROM dss_user_identity), true)");

    private static void AssertUserEqual(UserDto expected, UserDto? actual)
    {
        Assert.NotNull(actual);
        AssertScalarPropertiesEqual(expected, actual);
    }

    private static void AssertScalarPropertiesEqual<T>(T expected, T actual)
    {
        foreach (var property in typeof(T).GetProperties()
            .Where(x => x.PropertyType.IsValueType || x.PropertyType == typeof(string)))
        {
            Assert.Equal(property.GetValue(expected), property.GetValue(actual));
        }
    }

    private sealed class QueryCaptureInterceptor : DbCommandInterceptor
    {
        public List<string> Commands { get; } = new();

        public override ValueTask<DbDataReader> ReaderExecutedAsync(
            DbCommand command,
            CommandExecutedEventData eventData,
            DbDataReader result,
            CancellationToken cancellationToken = default)
        {
            Commands.Add(command.CommandText);
            return ValueTask.FromResult(result);
        }
    }
}
