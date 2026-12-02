using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using StrDss.Common;
using StrDss.Data.Entities;
using StrDss.Data.Repositories;
using StrDss.Model.UserDtos;
using Xunit;

namespace StrDss.Data.IntegrationTest;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public class RoleRepositoryShould : DatabaseTestBase
{
    public RoleRepositoryShould(PostgresFixture fixture) : base(fixture)
    {
    }

    private RoleRepository CreateRepository(DssDbContext context) =>
        new(context, CurrentUser, NullLogger<StrDssLogger>.Instance);

    [Fact]
    public async Task GetRoles_ReturnEveryRoleWithPermissionsAndReferenceFlag()
    {
        var expected = await DbContext.DssUserRoles.AsNoTracking()
            .Include(x => x.DssUserRolePrivileges)
            .Include(x => x.DssUserRoleAssignments)
            .ToListAsync();
        Assert.NotEmpty(expected);

        await using var context = CreateDbContext();
        var actual = await CreateRepository(context).GetRolesAsync(CancellationToken.None);

        Assert.Equal(expected.Select(x => x.UserRoleCd).OrderBy(x => x),
            actual.Select(x => x.UserRoleCd).OrderBy(x => x));
        foreach (var role in expected)
        {
            var dto = actual.Single(x => x.UserRoleCd == role.UserRoleCd);
            Assert.Equal(role.UserRoleNm, dto.UserRoleNm);
            Assert.Equal(role.UserRoleDsc, dto.UserRoleDsc);
            Assert.Equal(role.DssUserRolePrivileges.Select(x => x.UserPrivilegeCd).OrderBy(x => x),
                dto.Permissions.Select(x => x.UserPrivilegeCd).OrderBy(x => x));
            Assert.Equal(role.DssUserRoleAssignments.Any(), dto.IsReferenced);
        }
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task GetRole_ReturnTheRoleOrNull()
    {
        var expected = await DbContext.DssUserRoles.AsNoTracking()
            .Include(x => x.DssUserRolePrivileges)
            .OrderBy(x => x.UserRoleCd)
            .FirstAsync(x => x.DssUserRolePrivileges.Any());

        await using var context = CreateDbContext();
        var repository = CreateRepository(context);

        var actual = await repository.GetRoleAsync(expected.UserRoleCd, CancellationToken.None);

        Assert.NotNull(actual);
        Assert.Equal(expected.UserRoleNm, actual.UserRoleNm);
        Assert.Equal(expected.DssUserRolePrivileges.Select(x => x.UserPrivilegeCd).OrderBy(x => x),
            actual.Permissions.Select(x => x.UserPrivilegeCd).OrderBy(x => x));
        Assert.Null(await repository.GetRoleAsync($"missing_{Guid.NewGuid():N}", CancellationToken.None));
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task GetPermissions_ReturnEveryPrivilege()
    {
        var expected = await DbContext.DssUserPrivileges
            .Select(x => x.UserPrivilegeCd).ToListAsync();
        Assert.NotEmpty(expected);

        await using var context = CreateDbContext();
        var actual = await CreateRepository(context).GetPermissionsAsync(CancellationToken.None);

        Assert.Equal(expected.OrderBy(x => x), actual.Select(x => x.UserPrivilegeCd).OrderBy(x => x));
    }

    [Fact]
    public async Task CountActivePermissionIds_CountOnlyKnownPrivileges()
    {
        var known = await DbContext.DssUserPrivileges
            .OrderBy(x => x.UserPrivilegeCd).Select(x => x.UserPrivilegeCd).Take(2).ToListAsync();
        Assert.Equal(2, known.Count);

        await using var context = CreateDbContext();
        var repository = CreateRepository(context);

        Assert.Equal(2, await repository.CountActivePermissionIdsAsync(known, CancellationToken.None));
        Assert.Equal(2, await repository.CountActivePermissionIdsAsync(known.Append("missing_privilege"), CancellationToken.None));
        Assert.Equal(0, await repository.CountActivePermissionIdsAsync(new[] { "missing_privilege" }, CancellationToken.None));
        Assert.Equal(0, await repository.CountActivePermissionIdsAsync(Array.Empty<string>(), CancellationToken.None));
    }

    [Fact]
    public async Task DoesRoleCdExist_MatchOnlyExistingRoles()
    {
        var roleCd = await DbContext.DssUserRoles
            .OrderBy(x => x.UserRoleCd).Select(x => x.UserRoleCd).FirstAsync();

        await using var context = CreateDbContext();
        var repository = CreateRepository(context);

        Assert.True(await repository.DoesRoleCdExistAsync(roleCd, CancellationToken.None));
        Assert.False(await repository.DoesRoleCdExistAsync($"missing_{Guid.NewGuid():N}", CancellationToken.None));
    }

    [Fact]
    public async Task DoseRoleWithSamePermissionsExist_IgnoreOrderDuplicatesAndTheRoleItself()
    {
        var privileges = (await DbContext.DssUserPrivileges
            .OrderBy(x => x.UserPrivilegeCd).Select(x => x.UserPrivilegeCd).Take(2).ToListAsync());
        Assert.Equal(2, privileges.Count);
        var existingCd = RepositoryTestData.Unique("same_");
        DbContext.DssUserRoles.Add(new DssUserRole { UserRoleCd = existingCd, UserRoleNm = "Same permissions" });
        DbContext.SaveChanges();
        DbContext.DssUserRolePrivileges.AddRange(privileges.Select(x =>
            new DssUserRolePrivilege { UserRoleCd = existingCd, UserPrivilegeCd = x }));
        DbContext.SaveChanges();

        await using var context = CreateDbContext();
        var repository = CreateRepository(context);

        Assert.True(await repository.DoesRoleWithSamePermissionsExistAsync("another_role", privileges, CancellationToken.None));
        Assert.True(await repository.DoesRoleWithSamePermissionsExistAsync("another_role",
            privileges.AsEnumerable().Reverse().Concat(privileges), CancellationToken.None));
        Assert.False(await repository.DoesRoleWithSamePermissionsExistAsync("another_role", privileges.Take(1), CancellationToken.None));
        Assert.False(await repository.DoesRoleWithSamePermissionsExistAsync("another_role", new[] { "missing_privilege" }, CancellationToken.None));

        // The role being compared is excluded, so only another role with the same set counts.
        var otherRoleHasSameSet = await DbContext.DssUserRolePrivileges
            .Where(x => x.UserRoleCd != existingCd)
            .GroupBy(x => x.UserRoleCd)
            .Select(g => g.Select(x => x.UserPrivilegeCd).OrderBy(x => x).ToList())
            .ToListAsync();
        var expected = otherRoleHasSameSet.Any(x => x.SequenceEqual(privileges.OrderBy(p => p)));
        Assert.Equal(expected, await repository.DoesRoleWithSamePermissionsExistAsync(existingCd, privileges, CancellationToken.None));
    }

    [Fact]
    public async Task CreateRole_PersistRoleAndPermissions()
    {
        var roleCd = RepositoryTestData.Unique("new_");
        var permissions = await DbContext.DssUserPrivileges
            .OrderBy(x => x.UserPrivilegeCd).Select(x => x.UserPrivilegeCd).Take(2).ToListAsync();

        await using (var context = CreateDbContext())
        {
            await CreateRepository(context).CreateRoleAsync(new RoleUpdateDto
            {
                UserRoleCd = roleCd,
                UserRoleNm = "Created role",
                UserRoleDsc = "Created by the integration test",
                Permissions = permissions
            }, CancellationToken.None);
            context.SaveChanges();
        }

        var saved = await DbContext.DssUserRoles.AsNoTracking()
            .Include(x => x.DssUserRolePrivileges)
            .SingleAsync(x => x.UserRoleCd == roleCd);
        Assert.Equal("Created role", saved.UserRoleNm);
        Assert.Equal("Created by the integration test", saved.UserRoleDsc);
        Assert.Equal(permissions.OrderBy(x => x), saved.DssUserRolePrivileges.Select(x => x.UserPrivilegeCd).OrderBy(x => x));
    }

    [Fact]
    public async Task UpdateRole_ReplaceFieldsAndPermissions()
    {
        var roleCd = RepositoryTestData.Unique("upd_");
        var privileges = await DbContext.DssUserPrivileges
            .OrderBy(x => x.UserPrivilegeCd).Select(x => x.UserPrivilegeCd).Take(3).ToListAsync();
        Assert.Equal(3, privileges.Count);

        await using (var context = CreateDbContext())
        {
            await CreateRepository(context).CreateRoleAsync(new RoleUpdateDto
            {
                UserRoleCd = roleCd,
                UserRoleNm = "Before",
                Permissions = privileges.Take(2).ToList()
            }, CancellationToken.None);
            context.SaveChanges();
        }

        var current = await DbContext.DssUserRoles.AsNoTracking().SingleAsync(x => x.UserRoleCd == roleCd);

        await using (var context = CreateDbContext())
        {
            await CreateRepository(context).UpdateRoleAsync(new RoleUpdateDto
            {
                UserRoleCd = roleCd,
                UserRoleNm = "After",
                UserRoleDsc = "Updated description",
                UpdDtm = current.UpdDtm,
                Permissions = privileges.Skip(1).ToList()
            }, CancellationToken.None);
            context.SaveChanges();
        }

        var saved = await DbContext.DssUserRoles.AsNoTracking()
            .Include(x => x.DssUserRolePrivileges)
            .SingleAsync(x => x.UserRoleCd == roleCd);
        Assert.Equal("After", saved.UserRoleNm);
        Assert.Equal("Updated description", saved.UserRoleDsc);
        Assert.Equal(privileges.Skip(1).OrderBy(x => x),
            saved.DssUserRolePrivileges.Select(x => x.UserPrivilegeCd).OrderBy(x => x));
    }

    [Fact]
    public async Task DeleteRole_RemoveRoleAndItsPermissions()
    {
        var roleCd = RepositoryTestData.Unique("del_");
        var privilege = await DbContext.DssUserPrivileges
            .OrderBy(x => x.UserPrivilegeCd).Select(x => x.UserPrivilegeCd).FirstAsync();
        var keptRoleCd = await DbContext.DssUserRoles
            .OrderBy(x => x.UserRoleCd).Select(x => x.UserRoleCd).FirstAsync();
        var keptPermissionCount = await DbContext.DssUserRolePrivileges.CountAsync(x => x.UserRoleCd == keptRoleCd);

        await using (var context = CreateDbContext())
        {
            await CreateRepository(context).CreateRoleAsync(new RoleUpdateDto
            {
                UserRoleCd = roleCd,
                UserRoleNm = "Doomed",
                Permissions = new List<string> { privilege }
            }, CancellationToken.None);
            context.SaveChanges();
        }
        Assert.True(await DbContext.DssUserRoles.AnyAsync(x => x.UserRoleCd == roleCd));

        await using (var context = CreateDbContext())
        {
            await CreateRepository(context).DeleteRoleAsync(roleCd, CancellationToken.None);
            context.SaveChanges();
        }

        Assert.False(await DbContext.DssUserRoles.AnyAsync(x => x.UserRoleCd == roleCd));
        Assert.False(await DbContext.DssUserRolePrivileges.AnyAsync(x => x.UserRoleCd == roleCd));
        Assert.Equal(keptPermissionCount, await DbContext.DssUserRolePrivileges.CountAsync(x => x.UserRoleCd == keptRoleCd));
    }
}
