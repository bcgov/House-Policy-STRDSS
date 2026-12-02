using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using NetTopologySuite.Geometries;
using Npgsql;
using StrDss.Common;
using StrDss.Data.Entities;
using StrDss.Data.Repositories;
using StrDss.Model;
using StrDss.Model.OrganizationDtos;
using Xunit;

namespace StrDss.Data.IntegrationTest;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public class OrganizationRepositoryShould : DatabaseTestBase
{
    public OrganizationRepositoryShould(PostgresFixture fixture) : base(fixture)
    {
    }

    [Theory]
    [InlineData(null)]
    [InlineData("All")]
    [InlineData(OrganizationTypes.Platform)]
    [InlineData(OrganizationTypes.LGSub)]
    [InlineData("missing_type")]
    public async Task GetOrganizations_ProjectRequiredFieldsAndContacts(string? type)
    {
        var query = DbContext.DssOrganizations.AsNoTracking();
        query = type != null && type != "All"
            ? query.Where(x => x.OrganizationType == type)
            : query.Where(x => x.OrganizationType != OrganizationTypes.LGSub);
        var entities = await query.Include(x => x.DssOrganizationContactPeople)
            .OrderBy(x => x.OrganizationNm).ToListAsync();
        var expected = entities.Select(x => new OrganizationDto(x)).ToList();

        var interceptor = new QueryCaptureInterceptor();
        await using var context = CreateDbContext(interceptor);
        var repository = CreateRepository(context);

        var actual = await repository.GetOrganizationsAsync(type, CancellationToken.None);

        Assert.Equal(expected.Select(x => x.OrganizationId), actual.Select(x => x.OrganizationId));
        for (var i = 0; i < expected.Count; i++)
            AssertOrganizationEqual(expected[i], actual[i]);
        AssertProjectedQueries(interceptor);
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("All")]
    [InlineData(OrganizationTypes.Platform)]
    [InlineData(OrganizationTypes.LGSub)]
    [InlineData("missing_type")]
    public async Task GetOrganizations_CustomProjection_SelectsOnlyDropdownFields(string? type)
    {
        var organizations = await CreateRepository(DbContext).GetOrganizationsAsync(type, CancellationToken.None);

        var interceptor = new QueryCaptureInterceptor();
        await using var context = CreateDbContext(interceptor);
        var repository = CreateRepository(context);

        var actual = await repository.GetOrganizationsAsync(type, x => new DropdownNumDto
        {
            Id = x.OrganizationId,
            Description = x.OrganizationNm,
            LocalGovernmentType = x.LocalGovernmentType
        }, CancellationToken.None);

        Assert.Equal(organizations.OrderBy(x => x.OrganizationId)
                .Select(x => (x.OrganizationId, x.OrganizationNm, x.LocalGovernmentType)),
            actual.OrderBy(x => x.Id).Select(x => (x.Id, x.Description, x.LocalGovernmentType)));
        Assert.Equal(organizations.Select(x => x.OrganizationNm), actual.Select(x => x.Description));
        var sql = Assert.Single(interceptor.Commands);
        Assert.Matches(@"^SELECT \w+\.organization_id AS ""Id"", \w+\.organization_nm AS ""Description"", \w+\.local_government_type AS ""LocalGovernmentType""\s+FROM", sql);
        Assert.DoesNotContain("JOIN", sql.ToUpperInvariant());
        AssertProjectedQueries(interceptor);
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Theory]
    [InlineData("Id", true)]
    [InlineData("Id", false)]
    [InlineData("Code", true)]
    [InlineData("Code", false)]
    public async Task OrganizationLookups_PreserveFieldsAndContactLoading(string lookup, bool hasContacts)
    {
        var query = DbContext.DssOrganizations.AsNoTracking()
            .Where(x => x.DssOrganizationContactPeople.Any() == hasContacts);
        var entity = lookup == "Id"
            ? await query.Include(x => x.DssOrganizationContactPeople).OrderBy(x => x.OrganizationId).FirstAsync()
            : await query.OrderBy(x => x.OrganizationId).FirstAsync();
        var expected = new OrganizationDto(entity);
        if (lookup == "Id" && hasContacts)
            Assert.NotEmpty(expected.ContactPeople);

        var interceptor = new QueryCaptureInterceptor();
        await using var context = CreateDbContext(interceptor);
        var repository = CreateRepository(context);

        var actual = lookup == "Id"
            ? await repository.GetOrganizationByIdAsync(entity.OrganizationId, CancellationToken.None)
            : await repository.GetOrganizationByOrgCdAsync(entity.OrganizationCd.ToLowerInvariant());

        Assert.NotNull(actual);
        AssertOrganizationEqual(expected, actual);
        AssertProjectedQueries(interceptor);
        if (lookup == "Code")
            Assert.DoesNotContain("dss_organization_contact_person", Assert.Single(interceptor.Commands).ToLowerInvariant());
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task OrganizationLookups_ReturnNullWhenMissing()
    {
        var interceptor = new QueryCaptureInterceptor();
        await using var context = CreateDbContext(interceptor);
        var repository = CreateRepository(context);

        Assert.Null(await repository.GetOrganizationByIdAsync(long.MaxValue, CancellationToken.None));
        Assert.Null(await repository.GetOrganizationByOrgCdAsync($"missing_{Guid.NewGuid():N}"));

        Assert.Equal(2, interceptor.Commands.Count);
        AssertProjectedQueries(interceptor);
    }

    [Theory]
    [InlineData(OrganizationTypes.Platform, true)]
    [InlineData(OrganizationTypes.Platform, false)]
    [InlineData(OrganizationTypes.LGSub, true)]
    public async Task ManagingOrganizationLookups_ProjectOnlyScalarFields(string type, bool hasManagingOrganization)
    {
        var query = DbContext.DssOrganizations.AsNoTracking()
            .Where(x => x.OrganizationType == type && x.ManagingOrganizationId.HasValue == hasManagingOrganization);
        if (type == OrganizationTypes.Platform && !hasManagingOrganization)
            query = query.Where(x => x.InverseManagingOrganization.Any());
        var entity = await query.OrderBy(x => x.OrganizationId).FirstAsync();
        var expectedCodes = type == OrganizationTypes.Platform
            ? await DbContext.DssOrganizations
                .Where(x => x.OrganizationId == entity.OrganizationId || x.ManagingOrganizationId == entity.OrganizationId)
                .Select(x => x.OrganizationCd).ToListAsync()
            : new List<string> { entity.OrganizationCd };
        if (type == OrganizationTypes.Platform && !hasManagingOrganization)
            Assert.True(expectedCodes.Count > 1);

        var interceptor = new QueryCaptureInterceptor();
        await using var context = CreateDbContext(interceptor);
        var repository = CreateRepository(context);

        Assert.Equal(expectedCodes.OrderBy(x => x),
            (await repository.GetManagingOrgCdsAsync(entity.OrganizationId, CancellationToken.None)).OrderBy(x => x));
        Assert.Equal(entity.ManagingOrganizationId, await repository.GetManagingOrgIdAsync(entity.OrganizationId, CancellationToken.None));
        Assert.Null(await repository.GetManagingOrgIdAsync(long.MaxValue, CancellationToken.None));
        Assert.Empty(await repository.GetManagingOrgCdsAsync(long.MaxValue, CancellationToken.None));

        AssertProjectedQueries(interceptor);
        Assert.All(interceptor.Commands, sql => Assert.DoesNotContain("organization_nm", sql.ToLowerInvariant()));
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task JurisdictionReads_ProjectRequiredFields()
    {
        var entity = await DbContext.DssOrganizations.AsNoTracking()
            .Where(x => x.OrganizationType == OrganizationTypes.LGSub && x.AreaGeometry != null)
            .OrderBy(x => x.OrganizationId).FirstAsync();
        var expected = new JurisdictionsViewDto(entity);
        Assert.NotNull(new OrganizationDto(entity).AreaGeometry);
        var nonJurisdictionId = await DbContext.DssOrganizations
            .Where(x => x.OrganizationType != OrganizationTypes.LGSub)
            .Select(x => x.OrganizationId).FirstAsync();

        var interceptor = new QueryCaptureInterceptor();
        await using var context = CreateDbContext(interceptor);
        var repository = CreateRepository(context);

        var actual = await repository.GetJurisdictionAsync(entity.OrganizationId, CancellationToken.None);
        Assert.NotNull(actual);
        AssertScalarPropertiesEqual(expected, actual);
        Assert.Null(await repository.GetJurisdictionAsync(nonJurisdictionId, CancellationToken.None));
        Assert.Null(await repository.GetJurisdictionAsync(long.MaxValue, CancellationToken.None));

        var localGovs = await repository.GetLocalGovsAsync(0, 1, "OrganizationNm", "asc", CancellationToken.None);
        Assert.NotEmpty(localGovs.SourceList);
        foreach (var localGov in localGovs.SourceList)
        {
            var expectedChildren = (await DbContext.DssOrganizations.AsNoTracking()
                .Where(x => x.ManagingOrganizationId == localGov.OrganizationId)
                .OrderBy(x => x.OrganizationId).ToListAsync())
                .Select(x => new JurisdictionsViewDto(x)).ToList();
            var actualChildren = localGov.Jurisdictions.OrderBy(x => x.OrganizationId).ToList();
            Assert.Equal(expectedChildren.Count, actualChildren.Count);
            for (var i = 0; i < expectedChildren.Count; i++)
                AssertScalarPropertiesEqual(expectedChildren[i], actualChildren[i]);
        }
        Assert.Contains(localGovs.SourceList, x => x.Jurisdictions.Any());
        AssertProjectedQueries(interceptor);
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task LookupLists_ReadReferenceRowsWithRepositoryOrderingAndFilters()
    {
        var repository = CreateRepository(DbContext);

        var localGovTypes = await repository.GetLocalGovTypesAsync(CancellationToken.None);
        var economicRegions = await repository.GetEconomicRegionsAsync(CancellationToken.None);
        var organizationTypes = await repository.GetOrganizationTypesAsync(CancellationToken.None);
        var platformTypes = await repository.GetPlatformTypesAsync(CancellationToken.None);

        Assert.Equal(await DbContext.DssLocalGovernmentTypes.OrderBy(x => x.LocalGovernmentTypeSortNo)
            .Select(LocalGovTypeDto.Projection).ToListAsync(), localGovTypes, DtoComparer<LocalGovTypeDto>());
        Assert.Equal(await DbContext.DssEconomicRegions.OrderBy(x => x.EconomicRegionSortNo)
            .Select(EconomicRegionDto.Projection).ToListAsync(), economicRegions, DtoComparer<EconomicRegionDto>());
        Assert.Equal(await DbContext.DssOrganizationTypes.Where(x => x.OrganizationType != OrganizationTypes.LGSub)
            .Select(OrganizationTypeDto.Projection).ToListAsync(), organizationTypes, DtoComparer<OrganizationTypeDto>());
        Assert.Equal(await DbContext.DssPlatformTypes.Select(PlatformTypeDto.Projection).ToListAsync(),
            platformTypes, DtoComparer<PlatformTypeDto>());
    }

    [Fact]
    public async Task PlatformReads_ReturnRootPlatformsAndTheirSubsidiaries()
    {
        var repository = CreateRepository(DbContext);
        var expectedRoots = await DbContext.DssPlatformVws.Where(x => x.ManagingOrganizationId == null)
            .OrderBy(x => x.OrganizationNm).Select(PlatformViewDto.Projection).ToListAsync();

        var platforms = await repository.GetPlatformsAsync(0, 1, "OrganizationNm", "asc", CancellationToken.None);

        Assert.Equal(expectedRoots.Select(x => x.OrganizationId), platforms.SourceList.Select(x => x.OrganizationId));
        Assert.Equal(expectedRoots.Count, platforms.PageInfo.TotalCount);
        foreach (var platform in platforms.SourceList)
        {
            var expectedChildren = await DbContext.DssPlatformVws
                .Where(x => x.ManagingOrganizationId == platform.OrganizationId)
                .Select(PlatformViewDto.Projection).ToListAsync();
            Assert.Equal(expectedChildren.Select(x => x.OrganizationId).OrderBy(x => x),
                platform.Subsidiaries.Select(x => x.OrganizationId).OrderBy(x => x));
        }

        var rootWithChildren = platforms.SourceList.First(x => x.Subsidiaries.Any());
        var platformDetail = await repository.GetPlatformAsync(rootWithChildren.OrganizationId, CancellationToken.None);
        Assert.NotNull(platformDetail);
        Assert.Equal(rootWithChildren.OrganizationId, platformDetail.OrganizationId);
        Assert.Equal(rootWithChildren.Subsidiaries.Select(x => x.OrganizationId).OrderBy(x => x),
            platformDetail.Subsidiaries.Select(x => x.OrganizationId).OrderBy(x => x));
        Assert.Null(await repository.GetPlatformAsync(long.MaxValue, CancellationToken.None));
    }

    [Fact]
    public async Task SpatialMethods_ExecuteDatabaseFunctionAndRawSql()
    {
        var jurisdiction = await DbContext.DssOrganizations.AsNoTracking()
            .Where(x => x.OrganizationType == OrganizationTypes.LGSub && x.AreaGeometry != null && x.ManagingOrganizationId != null)
            .OrderBy(x => x.OrganizationId).FirstAsync();
        var point = (Point)jurisdiction.AreaGeometry!.PointOnSurface;
        point.SRID = 4326;
        var parent = await DbContext.DssOrganizations.AsNoTracking()
            .SingleAsync(x => x.OrganizationId == jurisdiction.ManagingOrganizationId);
        var repository = CreateRepository(DbContext);

        Assert.Equal(jurisdiction.OrganizationId, await repository.GetContainingOrganizationIdAsync(point));
        var requirements = await repository.GetStrRequirementsAsync(point.X, point.Y, CancellationToken.None);
        Assert.NotNull(requirements);
        Assert.Equal(parent.OrganizationNm, requirements.OrganizationNm);
        Assert.Equal(jurisdiction.IsPrincipalResidenceRequired, requirements.IsPrincipalResidenceRequired);
        Assert.Equal(jurisdiction.IsBusinessLicenceRequired, requirements.IsBusinessLicenceRequired);
        Assert.Equal(jurisdiction.IsStrProhibited, requirements.IsStrProhibited);
        Assert.Equal(jurisdiction.IsStraaExempt, requirements.IsStraaExempt);
        Assert.Null(await repository.GetContainingOrganizationIdAsync(new Point(0, 0) { SRID = 4326 }));
        Assert.Null(await repository.GetStrRequirementsAsync(0, 0, CancellationToken.None));
    }

    [Fact]
    public async Task DoesOrgCdExist_UsesCaseInsensitiveDatabaseLookup()
    {
        var orgCd = await DbContext.DssOrganizations.Select(x => x.OrganizationCd).FirstAsync();
        var repository = CreateRepository(DbContext);

        Assert.True(await repository.DoesOrgCdExistAsync(orgCd.ToLowerInvariant(), CancellationToken.None));
        Assert.False(await repository.DoesOrgCdExistAsync($"missing_{Guid.NewGuid():N}", CancellationToken.None));
    }

    [Fact]
    public async Task PlatformCreatesAndUpdates_PersistOrganizationsAndContacts()
    {
        var code = $"p{Guid.NewGuid():N}"[..25];
        var createdAt = DateTime.UtcNow;
        var create = new PlatformCreateDto
        {
            OrganizationCd = code,
            OrganizationNm = "Created platform",
            PlatformType = (await DbContext.DssPlatformTypes.Select(x => x.PlatformType).FirstAsync()),
            UpdDtm = createdAt,
            IsActive = true,
            PrimaryNoticeOfTakedownContactEmail = "notice@example.test",
            SecondaryNoticeOfTakedownContactEmail = "notice-secondary@example.test",
            PrimaryTakedownRequestContactEmail = "request@example.test"
        };
        var repository = CreateRepository(DbContext);
        var entity = await repository.CreatePlatformAsync(create, CancellationToken.None);
        await DbContext.SaveChangesAsync();
        DbContext.ChangeTracker.Clear();

        var persisted = await DbContext.DssOrganizations.Include(x => x.DssOrganizationContactPeople)
            .SingleAsync(x => x.OrganizationId == entity.OrganizationId);
        Assert.Equal(code.ToUpperInvariant(), persisted.OrganizationCd);
        Assert.Equal(OrganizationTypes.Platform, persisted.OrganizationType);
        Assert.Equal(4, persisted.DssOrganizationContactPeople.Count);

        var update = new PlatformUpdateDto
        {
            OrganizationId = entity.OrganizationId,
            OrganizationNm = "Updated platform",
            PlatformType = create.PlatformType,
            UpdDtm = createdAt.AddMinutes(1),
            IsActive = false,
            PrimaryNoticeOfTakedownContactEmail = "updated-notice@example.test",
            PrimaryTakedownRequestContactEmail = "updated-request@example.test"
        };
        await repository.UpdatePlatformAsync(update, CancellationToken.None);
        await DbContext.SaveChangesAsync();
        DbContext.ChangeTracker.Clear();

        persisted = await DbContext.DssOrganizations.Include(x => x.DssOrganizationContactPeople)
            .SingleAsync(x => x.OrganizationId == entity.OrganizationId);
        Assert.Equal(update.OrganizationNm, persisted.OrganizationNm);
        Assert.False(persisted.IsActive);
        Assert.Equal(3, persisted.DssOrganizationContactPeople.Count);
        Assert.Contains(persisted.DssOrganizationContactPeople, x => x.EmailAddressDsc == update.PrimaryNoticeOfTakedownContactEmail);
        Assert.DoesNotContain(persisted.DssOrganizationContactPeople, x => x.IsPrimary == false);
    }

    [Fact]
    public async Task PlatformSubs_CreateAndUpdatePersistently()
    {
        var parentId = await DbContext.DssOrganizations.Where(x => x.OrganizationType == OrganizationTypes.Platform && x.ManagingOrganizationId == null)
            .Select(x => x.OrganizationId).FirstAsync();
        var createdAt = DateTime.UtcNow;
        var create = new PlatformSubCreateDto
        {
            OrganizationCd = $"s{Guid.NewGuid():N}"[..25], OrganizationNm = "Created subsidiary", ManagingOrganizationId = parentId,
            IsActive = true, UpdDtm = createdAt, PrimaryNoticeOfTakedownContactEmail = "notice@example.test",
            PrimaryTakedownRequestContactEmail = "request@example.test"
        };
        var repository = CreateRepository(DbContext);
        var entity = await repository.CreatePlatformSubAsync(create, CancellationToken.None);
        await DbContext.SaveChangesAsync();
        DbContext.ChangeTracker.Clear();

        var update = new PlatformSubUpdateDto
        {
            OrganizationId = entity.OrganizationId, OrganizationNm = "Updated subsidiary", ManagingOrganizationId = parentId,
            IsActive = false, UpdDtm = createdAt.AddMinutes(1), PrimaryNoticeOfTakedownContactEmail = "updated@example.test",
            PrimaryTakedownRequestContactEmail = "updated-request@example.test"
        };
        await repository.UpdatePlatformSubAsync(update, CancellationToken.None);
        await DbContext.SaveChangesAsync();
        DbContext.ChangeTracker.Clear();

        var persisted = await DbContext.DssOrganizations.Include(x => x.DssOrganizationContactPeople)
            .SingleAsync(x => x.OrganizationId == entity.OrganizationId);
        Assert.Equal(create.OrganizationCd.ToUpperInvariant(), persisted.OrganizationCd);
        Assert.Equal(OrganizationTypes.Platform, persisted.OrganizationType);
        Assert.Equal(update.OrganizationNm, persisted.OrganizationNm);
        Assert.Equal(parentId, persisted.ManagingOrganizationId);
        Assert.False(persisted.IsActive);
        Assert.Equal(3, persisted.DssOrganizationContactPeople.Count);
    }

    [Fact]
    public async Task LocalGovernmentAndJurisdictionUpdates_PersistChanges()
    {
        var localGov = await DbContext.DssOrganizations.Where(x => x.OrganizationType == OrganizationTypes.LG && x.LocalGovernmentType != null)
            .OrderBy(x => x.OrganizationId).FirstAsync();
        var jurisdiction = await DbContext.DssOrganizations.Where(x => x.OrganizationType == OrganizationTypes.LGSub)
            .OrderBy(x => x.OrganizationId).FirstAsync();
        var timestamp = DateTime.UtcNow;
        var localGovUpdate = new LocalGovUpdateDto
        {
            OrganizationId = localGov.OrganizationId, OrganizationNm = "Updated local government",
            LocalGovernmentType = localGov.LocalGovernmentType!, BusinessLicenceFormatTxt = "TEST-{0}", UpdDtm = timestamp
        };
        var jurisdictionUpdate = new JurisdictionUpdateDto
        {
            OrganizationId = jurisdiction.OrganizationId, ManagingOrganizationId = jurisdiction.ManagingOrganizationId,
            IsPrincipalResidenceRequired = !(jurisdiction.IsPrincipalResidenceRequired ?? false),
            IsBusinessLicenceRequired = !(jurisdiction.IsBusinessLicenceRequired ?? false),
            IsStrProhibited = !(jurisdiction.IsStrProhibited ?? false), IsStraaExempt = !(jurisdiction.IsStraaExempt ?? false),
            IsActive = !(jurisdiction.IsActive ?? false), EconomicRegionDsc = jurisdiction.EconomicRegionDsc, UpdDtm = timestamp
        };
        var repository = CreateRepository(DbContext);
        await repository.UpdateLocalGovAsync(localGovUpdate, CancellationToken.None);
        await repository.UpdateJurisdictionAsync(jurisdictionUpdate, CancellationToken.None);
        await DbContext.SaveChangesAsync();
        DbContext.ChangeTracker.Clear();

        var persistedLg = await DbContext.DssOrganizations.SingleAsync(x => x.OrganizationId == localGov.OrganizationId);
        var persistedJurisdiction = await DbContext.DssOrganizations.SingleAsync(x => x.OrganizationId == jurisdiction.OrganizationId);
        Assert.Equal(localGovUpdate.OrganizationNm, persistedLg.OrganizationNm);
        Assert.Equal(localGovUpdate.BusinessLicenceFormatTxt, persistedLg.BusinessLicenceFormatTxt);
        Assert.Equal(jurisdictionUpdate.IsPrincipalResidenceRequired, persistedJurisdiction.IsPrincipalResidenceRequired);
        Assert.Equal(jurisdictionUpdate.IsBusinessLicenceRequired, persistedJurisdiction.IsBusinessLicenceRequired);
        Assert.Equal(jurisdictionUpdate.IsStrProhibited, persistedJurisdiction.IsStrProhibited);
        Assert.Equal(jurisdictionUpdate.IsStraaExempt, persistedJurisdiction.IsStraaExempt);
        Assert.Equal(jurisdictionUpdate.IsActive, persistedJurisdiction.IsActive);

        var localGovView = await repository.GetLocalGovAsync(localGov.OrganizationId, CancellationToken.None);
        Assert.NotNull(localGovView);
        Assert.Equal(localGovUpdate.OrganizationNm, localGovView.OrganizationNm);
        Assert.Null(await repository.GetLocalGovAsync(long.MaxValue, CancellationToken.None));
    }

    private OrganizationRepository CreateRepository(DssDbContext context) =>
        new(context, CurrentUser, NullLogger<StrDssLogger>.Instance,
            new ConnectionStringProvider(CreateDatabaseConfiguration(context)));

    private static IConfiguration CreateDatabaseConfiguration(DssDbContext context)
    {
        var connectionString = new NpgsqlConnectionStringBuilder(context.Database.GetDbConnection().ConnectionString);
        return new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DB_HOST"] = connectionString.Host, ["DB_NAME"] = connectionString.Database,
            ["DB_USER"] = connectionString.Username, ["DB_PASS"] = string.IsNullOrEmpty(connectionString.Password) ? "integration_test" : connectionString.Password,
            ["DB_PORT"] = connectionString.Port.ToString()
        }).Build();
    }

    private static IEqualityComparer<T> DtoComparer<T>() => new ScalarDtoComparer<T>();

    private sealed class ScalarDtoComparer<T> : IEqualityComparer<T>
    {
        public bool Equals(T? x, T? y) => x != null && y != null && typeof(T).GetProperties()
            .Where(p => p.PropertyType.IsValueType || p.PropertyType == typeof(string))
            .All(p => Equals(p.GetValue(x), p.GetValue(y)));
        public int GetHashCode(T obj) => 0;
    }

    private static void AssertOrganizationEqual(OrganizationDto expected, OrganizationDto actual)
    {
        AssertScalarPropertiesEqual(expected, actual);
        Assert.Null(actual.AreaGeometry);
        var expectedContacts = expected.ContactPeople.OrderBy(x => x.OrganizationContactPersonId).ToList();
        var actualContacts = actual.ContactPeople.OrderBy(x => x.OrganizationContactPersonId).ToList();
        Assert.Equal(expectedContacts.Count, actualContacts.Count);
        for (var i = 0; i < expectedContacts.Count; i++)
            AssertScalarPropertiesEqual(expectedContacts[i], actualContacts[i]);
    }

    private static void AssertScalarPropertiesEqual<T>(T expected, T actual)
    {
        foreach (var property in typeof(T).GetProperties()
            .Where(x => x.PropertyType.IsValueType || x.PropertyType == typeof(string)))
            Assert.Equal(property.GetValue(expected), property.GetValue(actual));
    }

    private static void AssertProjectedQueries(QueryCaptureInterceptor interceptor)
    {
        Assert.NotEmpty(interceptor.Commands);
        Assert.All(interceptor.Commands, sql =>
        {
            Assert.DoesNotContain("area_geometry", sql.ToLowerInvariant());
            Assert.DoesNotContain("source_attributes_json", sql.ToLowerInvariant());
        });
    }

    private sealed class QueryCaptureInterceptor : DbCommandInterceptor
    {
        public List<string> Commands { get; } = new();

        public override ValueTask<DbDataReader> ReaderExecutedAsync(
            DbCommand command, CommandExecutedEventData eventData, DbDataReader result,
            CancellationToken cancellationToken = default)
        {
            Commands.Add(command.CommandText);
            return ValueTask.FromResult(result);
        }
    }
}
