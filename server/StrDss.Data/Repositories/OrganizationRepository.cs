using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NetTopologySuite.Geometries;
using Npgsql;
using StrDss.Common;
using StrDss.Data.Entities;
using StrDss.Model;
using StrDss.Model.OrganizationDtos;
using System.Data;
using System.Linq.Expressions;

namespace StrDss.Data.Repositories
{
    public interface IOrganizationRepository
    {
        Task<List<LocalGovTypeDto>> GetLocalGovTypesAsync(CancellationToken cancellationToken);
        Task<List<EconomicRegionDto>> GetEconomicRegionsAsync(CancellationToken cancellationToken);
        Task<List<OrganizationTypeDto>> GetOrganizationTypesAsync(CancellationToken cancellationToken);
        Task<List<OrganizationDto>> GetOrganizationsAsync(string? type, CancellationToken cancellationToken);
        Task<List<TDto>> GetOrganizationsAsync<TDto>(string? type, Expression<Func<DssOrganization, TDto>> projection, CancellationToken cancellationToken);
        Task<OrganizationDto?> GetOrganizationByIdAsync(long orgId, CancellationToken cancellationToken);
        Task<List<string>> GetManagingOrgCdsAsync(long orgId, CancellationToken cancellationToken);
        Task<OrganizationDto> GetOrganizationByOrgCdAsync(string orgCd);
        Task<long?> GetContainingOrganizationIdAsync(Point point, CancellationToken cancellationToken = default);
        Task<long?> GetManagingOrgIdAsync(long orgId, CancellationToken cancellationToken);
        Task<StrRequirementsDto?> GetStrRequirementsAsync(double longitude, double latitude, CancellationToken cancellationToken);
        Task<PagedDto<PlatformViewDto>> GetPlatformsAsync(int pageSize, int pageNumber, string orderBy, string direction, CancellationToken cancellationToken);
        Task<PlatformViewDto?> GetPlatformAsync(long id, CancellationToken cancellationToken);
        Task<List<PlatformTypeDto>> GetPlatformTypesAsync(CancellationToken cancellationToken);
        Task<DssOrganization> CreatePlatformAsync(PlatformCreateDto dto, CancellationToken cancellationToken);
        Task<bool> DoesOrgCdExistAsync(string orgCd, CancellationToken cancellationToken);
        Task UpdatePlatformAsync(PlatformUpdateDto dto, CancellationToken cancellationToken);
        Task<DssOrganization> CreatePlatformSubAsync(PlatformSubCreateDto dto, CancellationToken cancellationToken);
        Task UpdatePlatformSubAsync(PlatformSubUpdateDto dto, CancellationToken cancellationToken);
        Task<PagedDto<LocalGovViewDto>> GetLocalGovsAsync(int pageSize, int pageNumber, string orderBy, string direction, CancellationToken cancellationToken);
        Task UpdateLocalGovAsync(LocalGovUpdateDto dto, CancellationToken cancellationToken);
        Task<LocalGovViewDto?> GetLocalGovAsync(long id, CancellationToken cancellationToken);
        Task<JurisdictionsViewDto?> GetJurisdictionAsync(long id, CancellationToken cancellationToken);
        Task UpdateJurisdictionAsync(JurisdictionUpdateDto dto, CancellationToken cancellationToken);
    }
    internal class OrganizationRepository : RepositoryBase<DssOrganization>, IOrganizationRepository
    {
        private readonly ConnectionStringProvider _connectionStringProvider;

        public OrganizationRepository(DssDbContext dbContext, ICurrentUser currentUser, ILogger<StrDssLogger> logger,
            ConnectionStringProvider connectionStringProvider)
            : base(dbContext, currentUser, logger)
        {
            _connectionStringProvider = connectionStringProvider;
        }
        public async Task<List<LocalGovTypeDto>> GetLocalGovTypesAsync(CancellationToken cancellationToken)
        {
            return await _dbContext.DssLocalGovernmentTypes
                .OrderBy(x => x.LocalGovernmentTypeSortNo)
                .Select(LocalGovTypeDto.Projection)
                .ToListAsync(cancellationToken);
        }

        public async Task<List<EconomicRegionDto>> GetEconomicRegionsAsync(CancellationToken cancellationToken)
        {
            return await _dbContext.DssEconomicRegions
                .OrderBy(x => x.EconomicRegionSortNo)
                .Select(EconomicRegionDto.Projection)
                .ToListAsync(cancellationToken);
        }

        public async Task<List<OrganizationTypeDto>> GetOrganizationTypesAsync(CancellationToken cancellationToken)
        {
            return await _dbContext.DssOrganizationTypes
                .Where(x => x.OrganizationType != OrganizationTypes.LGSub)
                .Select(OrganizationTypeDto.Projection)
                .ToListAsync(cancellationToken);
        }

        public async Task<List<PlatformTypeDto>> GetPlatformTypesAsync(CancellationToken cancellationToken)
        {
            return await _dbContext.DssPlatformTypes
                .Select(PlatformTypeDto.Projection)
                .ToListAsync(cancellationToken);
        }

        public async Task<List<OrganizationDto>> GetOrganizationsAsync(string? type, CancellationToken cancellationToken)
        {
            var query = FilterByOrganizationType(_dbSet, type);

            var organizations = await query.OrderBy(x => x.OrganizationNm)
                .ThenBy(x => x.OrganizationId)
                .Select(OrganizationDto.Projection)
                .ToListAsync(cancellationToken);

            await LoadContactPeopleAsync(organizations, query.Select(x => x.OrganizationId), cancellationToken);

            return organizations;
        }

        public async Task<List<TDto>> GetOrganizationsAsync<TDto>(string? type, Expression<Func<DssOrganization, TDto>> projection, CancellationToken cancellationToken)
        {
            return await FilterByOrganizationType(_dbSet, type)
                .OrderBy(x => x.OrganizationNm)
                .Select(projection)
                .ToListAsync(cancellationToken);
        }

        private static IQueryable<DssOrganization> FilterByOrganizationType(IQueryable<DssOrganization> query, string? type)
        {
            return type != null && type != "All"
                ? query.Where(x => x.OrganizationType == type)
                : query.Where(x => x.OrganizationType != OrganizationTypes.LGSub);
        }

        private async Task LoadContactPeopleAsync(
            List<OrganizationDto> organizations,
            IQueryable<long> organizationIds,
            CancellationToken cancellationToken)
        {
            if (organizations.Count == 0) return;

            var contacts = (await _dbContext.DssOrganizationContactPeople
                .Where(x => organizationIds.Contains(x.ContactedThroughOrganizationId))
                .Select(ContactPersonDto.Projection)
                .ToListAsync(cancellationToken))
                .ToLookup(x => x.ContactedThroughOrganizationId);

            foreach (var organization in organizations)
            {
                organization.ContactPeople = contacts[organization.OrganizationId].ToList();
            }
        }

        public async Task<OrganizationDto?> GetOrganizationByIdAsync(long orgId, CancellationToken cancellationToken)
        {
            var query = _dbSet.Where(x => x.OrganizationId == orgId);

            var organization = await query
                .Select(OrganizationDto.Projection)
                .FirstOrDefaultAsync(cancellationToken);

            if (organization != null)
            {
                await LoadContactPeopleAsync([organization], query.Select(x => x.OrganizationId), cancellationToken);
            }

            return organization;
        }

        public async Task<List<string>> GetManagingOrgCdsAsync(long orgId, CancellationToken cancellationToken)
        {
            var org = await _dbSet
                .Where(x => x.OrganizationId == orgId)
                .Select(x => new { x.OrganizationType, x.OrganizationCd })
                .FirstOrDefaultAsync(cancellationToken);

            if (org == null) return new List<string>();

            if (org.OrganizationType != OrganizationTypes.Platform)
                return new List<string> { org.OrganizationCd };

            var orgCds = await _dbSet
                .Where(x => x.OrganizationId == orgId || x.ManagingOrganizationId == orgId)
                .Select(x => x.OrganizationCd)
                .ToListAsync(cancellationToken);

            return orgCds;
        }

        public async Task<OrganizationDto> GetOrganizationByOrgCdAsync(string orgCd)
        {
            var org = await _dbSet
                .Where(x => x.OrganizationCd == orgCd.ToUpper())
                .Select(OrganizationDto.Projection)
                .FirstOrDefaultAsync();

            return org!;
        }

        public async Task<long?> GetContainingOrganizationIdAsync(Point point, CancellationToken cancellationToken = default)
        {
            await using var dataSource = new NpgsqlDataSourceBuilder(_connectionStringProvider.GetConnectionString())
                .UseNetTopologySuite()
                .Build();

            await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

            await using var command = new NpgsqlCommand("SELECT dss_containing_organization_id(@p_point)", connection);

            command.Parameters.AddWithValue("@p_point", point);

            var result = await command.ExecuteScalarAsync(cancellationToken);

            return result == DBNull.Value ? null : (long)result!;
        }

        public async Task<long?> GetManagingOrgIdAsync(long orgId, CancellationToken cancellationToken)
        {
            return await _dbSet
                .Where(x => x.OrganizationId == orgId)
                .Select(x => x.ManagingOrganizationId)
                .FirstOrDefaultAsync(cancellationToken);
        }

        public async Task<StrRequirementsDto?> GetStrRequirementsAsync(double longitude, double latitude, CancellationToken cancellationToken)
        {
            var point = new Point(longitude, latitude) { SRID = 4326 };

            var strRequirement = await _dbContext.DssOrganizations
                .FromSqlRaw(@"
                    SELECT p.organization_nm, c.is_principal_residence_required, c.is_business_licence_required, c.is_str_prohibited, c.is_straa_exempt
                    FROM dss_organization c, dss_organization p
                    WHERE p.organization_id = c.managing_organization_id and c.organization_id = dss_containing_organization_id({0})", point)

                .Select(o => new StrRequirementsDto
                {
                    OrganizationNm = o.OrganizationNm,
                    IsPrincipalResidenceRequired = o.IsPrincipalResidenceRequired,
                    IsBusinessLicenceRequired = o.IsBusinessLicenceRequired,
                    IsStrProhibited = o.IsStrProhibited,
                    IsStraaExempt = o.IsStraaExempt
                })
                .OrderBy(o => o.OrganizationNm)
                .FirstOrDefaultAsync(cancellationToken);

            return strRequirement;
        }

        public async Task<PagedDto<PlatformViewDto>> GetPlatformsAsync(int pageSize, int pageNumber, string orderBy, string direction, CancellationToken cancellationToken)
        {
            var query = _dbContext.DssPlatformVws.Where(x => x.ManagingOrganizationId == null);

            var platforms = await PageAsync(query, pageSize, pageNumber, orderBy, direction, PlatformViewDto.Projection, cancellationToken);

            var platformIds = platforms.SourceList.Select(x => x.OrganizationId).ToList();

            if (platformIds.Count > 0)
            {
                var subsidiaries = (await _dbContext.DssPlatformVws
                    .Where(x => x.ManagingOrganizationId != null && platformIds.Contains(x.ManagingOrganizationId.Value))
                    .Select(PlatformViewDto.Projection)
                    .ToListAsync(cancellationToken))
                    .ToLookup(x => x.ManagingOrganizationId);

                foreach (var platform in platforms.SourceList)
                {
                    platform.Subsidiaries = subsidiaries[platform.OrganizationId].ToList();
                }
            }

            return platforms;
        }

        public async Task<PlatformViewDto?> GetPlatformAsync(long id, CancellationToken cancellationToken)
        {
            var platform = await _dbContext.DssPlatformVws
                .Where(x => x.OrganizationId == id)
                .Select(PlatformViewDto.Projection)
                .FirstOrDefaultAsync(cancellationToken);

            if (platform == null)
                return null;

            platform.Subsidiaries = await _dbContext.DssPlatformVws
                .Where(x => x.ManagingOrganizationId == id)
                .Select(PlatformViewDto.Projection)
                .ToListAsync(cancellationToken);

            return platform;
        }

        public async Task<DssOrganization> CreatePlatformAsync(PlatformCreateDto dto, CancellationToken cancellationToken)
        {
            var entity = dto.ToSource();

            entity.OrganizationCd = dto.OrganizationCd.ToUpperInvariant();
            entity.OrganizationType = OrganizationTypes.Platform;

            await _dbSet.AddAsync(entity, cancellationToken);

            CreateContact(entity, EmailMessageTypes.NoticeOfTakedown, dto.PrimaryNoticeOfTakedownContactEmail, true);
            CreateContact(entity, EmailMessageTypes.NoticeOfTakedown, dto.SecondaryNoticeOfTakedownContactEmail, false);
            CreateContact(entity, EmailMessageTypes.TakedownRequest, dto.PrimaryTakedownRequestContactEmail, true);
            CreateContact(entity, EmailMessageTypes.TakedownRequest, dto.SecondaryTakedownRequestContactEmail, false);
            CreateContact(entity, EmailMessageTypes.BatchTakedownRequest, dto.PrimaryTakedownRequestContactEmail, true);
            CreateContact(entity, EmailMessageTypes.BatchTakedownRequest, dto.SecondaryTakedownRequestContactEmail, false);

            return entity;
        }

        private void CreateContact(DssOrganization entity, string messageType, string? emailAddress, bool isPrimary)
        {
            if (!string.IsNullOrEmpty(emailAddress))
            {
                entity.DssOrganizationContactPeople.Add(new DssOrganizationContactPerson
                {
                    EmailAddressDsc = emailAddress,
                    IsPrimary = isPrimary,
                    EmailMessageType = messageType
                });
            }
        }

        public async Task<bool> DoesOrgCdExistAsync(string orgCd, CancellationToken cancellationToken)
        {
            return await _dbSet.AnyAsync(x => x.OrganizationCd == orgCd.ToUpperInvariant(), cancellationToken);
        }

        public async Task UpdatePlatformAsync(PlatformUpdateDto dto, CancellationToken cancellationToken)
        {
            var entity = await _dbSet
                .Include(x => x.DssOrganizationContactPeople)
                .FirstAsync(x => x.OrganizationId == dto.OrganizationId, cancellationToken);

            dto.ApplyToSource(entity);

            UpdateContact(entity, EmailMessageTypes.NoticeOfTakedown, dto.PrimaryNoticeOfTakedownContactEmail, true);
            UpdateContact(entity, EmailMessageTypes.NoticeOfTakedown, dto.SecondaryNoticeOfTakedownContactEmail, false);
            UpdateContact(entity, EmailMessageTypes.TakedownRequest, dto.PrimaryTakedownRequestContactEmail, true);
            UpdateContact(entity, EmailMessageTypes.TakedownRequest, dto.SecondaryTakedownRequestContactEmail, false);
            UpdateContact(entity, EmailMessageTypes.BatchTakedownRequest, dto.PrimaryTakedownRequestContactEmail, true);
            UpdateContact(entity, EmailMessageTypes.BatchTakedownRequest, dto.SecondaryTakedownRequestContactEmail, false);
        }

        private void UpdateContact(DssOrganization entity, string messageType, string? emailAddress, bool isPrimary)
        {
            var contact = entity.DssOrganizationContactPeople
                .FirstOrDefault(x => x.EmailMessageType == messageType
                    && (isPrimary ? x.IsPrimary == isPrimary : x.IsPrimary == false || x.IsPrimary == null));

            if (contact == null)
            {
                CreateContact(entity, messageType, emailAddress, isPrimary);
            }
            else
            {
                if (string.IsNullOrEmpty(emailAddress))
                {
                    _dbContext.DssOrganizationContactPeople.Remove(contact);
                }
                else
                {
                    contact.EmailAddressDsc = emailAddress;
                }
            }
        }

        public async Task<DssOrganization> CreatePlatformSubAsync(PlatformSubCreateDto dto, CancellationToken cancellationToken)
        {
            var entity = new DssOrganization
            {
                OrganizationCd = dto.OrganizationCd.ToUpperInvariant(),
                OrganizationNm = dto.OrganizationNm,
                OrganizationType = OrganizationTypes.Platform,
                ManagingOrganizationId = dto.ManagingOrganizationId,
                IsActive = dto.IsActive,
                UpdDtm = dto.UpdDtm,
            };

            await _dbSet.AddAsync(entity, cancellationToken);

            CreateContact(entity, EmailMessageTypes.NoticeOfTakedown, dto.PrimaryNoticeOfTakedownContactEmail, true);
            CreateContact(entity, EmailMessageTypes.NoticeOfTakedown, dto.SecondaryNoticeOfTakedownContactEmail, false);
            CreateContact(entity, EmailMessageTypes.TakedownRequest, dto.PrimaryTakedownRequestContactEmail, true);
            CreateContact(entity, EmailMessageTypes.TakedownRequest, dto.SecondaryTakedownRequestContactEmail, false);
            CreateContact(entity, EmailMessageTypes.BatchTakedownRequest, dto.PrimaryTakedownRequestContactEmail, true);
            CreateContact(entity, EmailMessageTypes.BatchTakedownRequest, dto.SecondaryTakedownRequestContactEmail, false);

            return entity;
        }

        public async Task UpdatePlatformSubAsync(PlatformSubUpdateDto dto, CancellationToken cancellationToken)
        {
            var entity = await _dbSet
                .Include(x => x.DssOrganizationContactPeople)
                .FirstAsync(x => x.OrganizationId == dto.OrganizationId, cancellationToken);

            entity.OrganizationNm = dto.OrganizationNm;
            entity.ManagingOrganizationId = dto.ManagingOrganizationId;
            entity.IsActive = dto.IsActive;
            entity.UpdDtm = dto.UpdDtm;

            UpdateContact(entity, EmailMessageTypes.NoticeOfTakedown, dto.PrimaryNoticeOfTakedownContactEmail, true);
            UpdateContact(entity, EmailMessageTypes.NoticeOfTakedown, dto.SecondaryNoticeOfTakedownContactEmail, false);
            UpdateContact(entity, EmailMessageTypes.TakedownRequest, dto.PrimaryTakedownRequestContactEmail, true);
            UpdateContact(entity, EmailMessageTypes.TakedownRequest, dto.SecondaryTakedownRequestContactEmail, false);
            UpdateContact(entity, EmailMessageTypes.BatchTakedownRequest, dto.PrimaryTakedownRequestContactEmail, true);
            UpdateContact(entity, EmailMessageTypes.BatchTakedownRequest, dto.SecondaryTakedownRequestContactEmail, false);
        }

        public async Task<PagedDto<LocalGovViewDto>> GetLocalGovsAsync(int pageSize, int pageNumber, string orderBy, string direction, CancellationToken cancellationToken)
        {
            var query = _dbContext.DssLocalGovVws.AsQueryable();

            var lgs = await PageAsync(query, pageSize, pageNumber, orderBy, direction, LocalGovViewDto.Projection, cancellationToken);

            var lgIds = lgs.SourceList.Select(x => x.OrganizationId).ToList();

            if (lgIds.Count > 0)
            {
                var jurisdictions = (await _dbSet
                    .Where(x => x.ManagingOrganizationId != null && lgIds.Contains(x.ManagingOrganizationId.Value))
                    .Select(JurisdictionsViewDto.Projection)
                    .ToListAsync(cancellationToken))
                    .ToLookup(x => x.ManagingOrganizationId);

                foreach (var lg in lgs.SourceList)
                {
                    lg.Jurisdictions = jurisdictions[lg.OrganizationId].ToList();
                }
            }

            return lgs;
        }

        public async Task UpdateLocalGovAsync(LocalGovUpdateDto dto, CancellationToken cancellationToken)
        {
            var entity = await _dbSet
                .FirstAsync(x => x.OrganizationId == dto.OrganizationId, cancellationToken);

            entity.OrganizationNm = dto.OrganizationNm;
            entity.LocalGovernmentType = dto.LocalGovernmentType;
            entity.BusinessLicenceFormatTxt = dto.BusinessLicenceFormatTxt;
            entity.UpdDtm = dto.UpdDtm;
        }

        public async Task<LocalGovViewDto?> GetLocalGovAsync(long id, CancellationToken cancellationToken)
        {
            return await _dbContext.DssLocalGovVws
                .Where(x => x.OrganizationId == id)
                .Select(LocalGovViewDto.Projection)
                .FirstOrDefaultAsync(cancellationToken);
        }

        public async Task<JurisdictionsViewDto?> GetJurisdictionAsync(long id, CancellationToken cancellationToken)
        {
            return await _dbSet
                .Where(x => x.OrganizationType == OrganizationTypes.LGSub && x.OrganizationId == id)
                .Select(JurisdictionsViewDto.Projection)
                .FirstOrDefaultAsync(cancellationToken);
        }

        public async Task UpdateJurisdictionAsync(JurisdictionUpdateDto dto, CancellationToken cancellationToken)
        {
            var entity = await _dbSet
                .FirstAsync(x => x.OrganizationId == dto.OrganizationId, cancellationToken);

            dto.ApplyToSource(entity);
        }
    }
}
