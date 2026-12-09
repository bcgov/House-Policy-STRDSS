using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using NpgsqlTypes;
using StrDss.Common;
using StrDss.Data.Entities;
using StrDss.Model;
using StrDss.Model.DelistingDtos;
using StrDss.Model.RentalReportDtos;
using System.Diagnostics;
using System.Data.Common;

namespace StrDss.Data.Repositories
{
    public interface IRentalListingRepository
    {
        Task<PagedDto<RentalListingTableRowDto>> GetRentalListingsAsync(string? all, string? address, string? url, string? listingId, string? hostName, string? businessLicence, string? registrationNumber,
            bool? prRequirement, bool? blRequirement, long? lgId, bool recent, int pageSize, int pageNumber, string orderBy, string direction, bool includeTotalCount, CancellationToken cancellationToken);
        Task<int> GetRentalListingsCountAsync(string? all, string? address, string? url, string? listingId, string? hostName, string? businessLicence, string? registrationNumber,
            bool? prRequirement, bool? blRequirement, long? lgId, bool recent, CancellationToken cancellationToken);
        Task<int> GetGroupedRentalListingsCountAsync(string? all, string? address, string? url, string? listingId, string? hostName, string? businessLicence, string? registrationNumber,
            bool? prRequirement, bool? blRequirement, long? lgId, bool recent, CancellationToken cancellationToken);
        Task<PagedDto<RentalListingGroupSummaryDto>> GetGroupedRentalListingsPagedAsync(string? all, string? address, string? url, string? listingId, string? hostName, string? businessLicence, string? registrationNumber,
            bool? prRequirement, bool? blRequirement, long? lgId, bool recent, int pageSize, int pageNumber, string orderBy, string direction, bool includeTotalCount, CancellationToken cancellationToken);
        Task<List<RentalListingTableRowDto>> GetGroupedListingChildrenAsync(string? all, string? address, string? url, string? listingId, string? hostName, string? businessLicence, string? registrationNumber,
            bool? prRequirement, bool? blRequirement, long? lgId, bool recent, string? bcRegistryNo, string? matchAddressTxt, string? matchUnitNo, string? effectiveHostNm, string? effectiveBusinessLicenceNo, CancellationToken cancellationToken);
        Task<int> CountHostListingsAsync(string hostName, CancellationToken cancellationToken);
        Task<RentalListingViewDto?> GetRentalListingAsync(long rentaListingId, bool loadHistory, CancellationToken cancellationToken);
        Task<RentalListingForTakedownDto?> GetRentalListingForTakedownActionAsync(long rentlListingId, bool includeHostEmails, CancellationToken cancellationToken);
        Task<List<long>> GetRentalListingIdsToExport();
        Task<RentalListingExportDto?> GetRentalListingToExport(long rentalListingId);
        Task<DssRentalListingExtract> GetOrCreateRentalListingExtractByOrgId(long organizationId);
        Task<DssRentalListingExtract> GetOrCreateRentalListingExtractByExtractNm(string name);
        Task<List<RentalListingExtractDto>> GetRetalListingExportsAsync(CancellationToken cancellationToken);
        Task<RentalListingExtractDto?> GetRetalListingExportAsync(long extractId, CancellationToken cancellationToken);
        Task<RentalListingExtractDto?> GetRetalListingExportByNameAsync(string extractName, CancellationToken cancellationToken);
        Task ConfirmAddressAsync(long rentalListingId, CancellationToken cancellationToken);
        Task<DssRentalListing> UpdateAddressAsync(UpdateListingAddressDto dto, CancellationToken cancellationToken);
        DateTime GetLatestRentalListingExportTime();
        Task<bool> ListingDataToProcessExists();
        Task LinkBizLicenceAsync(long rentalListingId, long licenceId, CancellationToken cancellationToken);
        Task UnLinkBizLicenceAsync(long rentalListingId, CancellationToken cancellationToken);
        Task ResetLgTransferFlag();
        Task<bool> DismissIdUpdatedStatusAsync(long rentalListingId, CancellationToken cancellationToken);
    }
    internal partial class RentalListingRepository : RepositoryBase<DssRentalListingVw>, IRentalListingRepository
    {
        private IUserRepository _userRepo;

        public RentalListingRepository(DssDbContext dbContext, ICurrentUser currentUser, ILogger<StrDssLogger> logger,
            IUserRepository userRepo) 
            : base(dbContext, currentUser, logger)
        {
            _userRepo = userRepo;
        }
        private static readonly HashSet<string> AllowedSortColumns = new(StringComparer.OrdinalIgnoreCase)
        {
            "latestReportPeriodYm", "registrationNumber", "matchAddressTxt", "nightsBookedYtdQty",
            "businessLicenceNo", "businessLicenceNoMatched", "platformListingNo",
            "lastActionNm", "lastActionDtm"
        };

        private static readonly HashSet<string> GroupedAllowedSortColumns = new(StringComparer.OrdinalIgnoreCase)
        {
            "latestReportPeriodYm", "effectiveHostNm", "matchAddressTxt", "effectiveBusinessLicenceNo",
            "lastActionNm", "lastActionDtm"
        };

        /// <summary>
        /// Builds the base IQueryable for the listing grid and counts.
        /// Last action and latest report period come from dss_rental_listing_summary.
        /// Projects directly to <see cref="RentalListingTableRowDto"/>.
        /// Filters and sorts on LatestReportPeriodYm, LastActionDtm, and LastActionNm stay on this IQueryable so they translate to SQL.
        /// </summary>
        internal IQueryable<RentalListingTableRowDto> GetRentalListingsTableBaseQuery()
        {
            var currentListings = _dbContext.DssRentalListings
                .Where(drl => drl.IncludingRentalListingReportId == null);

            return from drl in currentListings
                   join org in _dbContext.DssOrganizations on drl.OfferingOrganizationId equals org.OrganizationId
                   join dlst in _dbContext.DssListingStatusTypes on drl.ListingStatusType equals dlst.ListingStatusType into dlstJ
                   from dlst in dlstJ.DefaultIfEmpty()
                   join dpa in _dbContext.DssPhysicalAddresses on drl.LocatingPhysicalAddressId equals dpa.PhysicalAddressId into dpaJ
                   from dpa in dpaJ.DefaultIfEmpty()
                   join lgs in _dbContext.DssOrganizations on (dpa != null && dpa.MatchScoreAmt > 1 && dpa.ContainingOrganizationId != null ? dpa.ContainingOrganizationId : (long?)null) equals (long?)lgs.OrganizationId into lgsJ
                   from lgs in lgsJ.DefaultIfEmpty()
                   join lg in _dbContext.DssOrganizations on (lgs != null ? lgs.ManagingOrganizationId : (long?)null) equals (long?)lg.OrganizationId into lgJ
                   from lg in lgJ.DefaultIfEmpty()
                   join dbl in _dbContext.DssBusinessLicences on drl.GoverningBusinessLicenceId equals (long?)dbl.BusinessLicenceId into dblJ
                   from dbl in dblJ.DefaultIfEmpty()
                   join sm in _dbContext.DssRentalListingSummaries
                       on drl.RentalListingId equals sm.RentalListingId into smJ
                   from sm in smJ.DefaultIfEmpty()
                   select new RentalListingTableRowDto
                   {
                       RentalListingId = drl.RentalListingId,
                       LatestReportPeriodYm = sm != null ? sm.LatestReportPeriodYm : null,
                       OfferingOrganizationId = drl.OfferingOrganizationId,
                       PlatformListingNo = drl.PlatformListingNo,
                       EffectiveBusinessLicenceNo = drl.EffectiveBusinessLicenceNo,
                       EffectiveHostNm = drl.EffectiveHostNm,
                       IsLgTransferred = drl.IsLgTransferred,
                       IsTakenDown = drl.IsTakenDown,
                       BcRegistryNo = drl.BcRegistryNo,
                       MatchAddressTxt = dpa != null ? dpa.MatchAddressTxt : null,
                       MatchUnitNo = dpa != null ? dpa.UnitNo : null,
                       MatchScoreAmt = dpa != null ? dpa.MatchScoreAmt : null,
                       IsMatchVerified = dpa != null ? dpa.IsMatchVerified : null,
                       IsMatchCorrected = dpa != null ? dpa.IsMatchCorrected : null,
                       IsChangedAddress = drl.IsChangedAddress,
                       NightsBookedYtdQty = drl.NightsBookedQty,
                       BusinessLicenceNo = drl.BusinessLicenceNo,
                       BusinessLicenceNoMatched = dbl != null ? dbl.BusinessLicenceNo : null,
                       IsChangedBusinessLicence = drl.IsChangedBusinessLicence,
                       LastActionDtm = sm != null ? sm.LastActionDtm : null,
                       LastActionNm = sm != null ? sm.LastActionNm : null,
                       PlatformListingUrl = drl.PlatformListingUrl,
                       OfferingOrganizationNm = org.OrganizationNm,
                       TakeDownReason = drl.TakeDownReason,
                       ManagingOrganizationId = (dpa != null && dpa.MatchScoreAmt > 1 && lg != null) ? lg.OrganizationId : (long?)null,
                       ListingStatusType = dlst != null ? dlst.ListingStatusType : drl.ListingStatusType,
                       IsPrincipalResidenceRequired = (dpa != null && dpa.MatchScoreAmt > 1 && lgs != null) ? lgs.IsPrincipalResidenceRequired : null,
                       IsBusinessLicenceRequired = (dpa != null && dpa.MatchScoreAmt > 1 && lgs != null) ? lgs.IsBusinessLicenceRequired : null,
                       BusinessLicenceId = drl.GoverningBusinessLicenceId,
                       BusinessLicenceExpiryDt = dbl != null ? (DateOnly?)dbl.ExpiryDt : null,
                       LicenceStatusType = dbl != null ? dbl.LicenceStatusType : null
                   };
        }

        /// <summary>
        /// Applies the "recent" filter in a single SQL round trip by using a subquery for platforms
        /// that reported for the target month instead of materializing a list with .ToList().
        /// </summary>
        private IQueryable<RentalListingTableRowDto> ApplyRecentFilterTable(IQueryable<RentalListingTableRowDto> query)
        {
            var currentDate = DateUtils.ConvertUtcToPacificTime(DateTime.UtcNow);
            var currentDayOfMonth = currentDate.Day;
            var currentMonth = new DateOnly(currentDate.Year, currentDate.Month, 1);
            var targetReportMonth = currentMonth.AddMonths(-1);
            var fallbackReportMonth = targetReportMonth.AddMonths(-1);

            // Subquery: organizations that reported for the target month (translated to SQL IN (subquery), no extra round trip)
            var platformsReportedTargetMonth = _dbContext.DssRentalListingReports
                .Where(r => r.ReportPeriodYm == targetReportMonth)
                .Select(r => r.ProvidingOrganizationId)
                .Distinct();

            if (currentDayOfMonth <= 19)
            {
                query = query.Where(x =>
                    (platformsReportedTargetMonth.Contains(x.OfferingOrganizationId ?? 0) && x.LatestReportPeriodYm == targetReportMonth) ||
                    (!platformsReportedTargetMonth.Contains(x.OfferingOrganizationId ?? 0) && x.LatestReportPeriodYm == fallbackReportMonth));
            }
            else
            {
                query = query.Where(x => x.LatestReportPeriodYm == targetReportMonth);
            }

            return query;
        }

        private void ApplyFiltersTable(string? all, string? address, string? url, string? listingId, string? hostName, string? businessLicence, string? registrationNumber,
            bool? prRequirement, bool? blRequirement, long? lgId, ref IQueryable<RentalListingTableRowDto> query)
        {
            if (all != null && all.IsNotEmpty())
            {
                var allPattern = $"%{all}%";
                var sanitizedAll = CommonUtils.SanitizeAndUppercaseString(all);
                var sanitizedAllPattern = $"%{sanitizedAll}%";
                query = query.Where(x =>
                    (x.MatchAddressTxt != null && EF.Functions.ILike(x.MatchAddressTxt, allPattern)) ||
                    (x.PlatformListingUrl != null && EF.Functions.ILike(x.PlatformListingUrl, allPattern)) ||
                    (x.PlatformListingNo != null && EF.Functions.ILike(x.PlatformListingNo, allPattern)) ||
                    (x.EffectiveBusinessLicenceNo != null && x.EffectiveBusinessLicenceNo.StartsWith(sanitizedAll)) ||
                    (x.BcRegistryNo != null && EF.Functions.ILike(x.BcRegistryNo, allPattern)) ||
                    (x.EffectiveHostNm != null && EF.Functions.ILike(x.EffectiveHostNm, sanitizedAllPattern)));
            }

            if (address != null && address.IsNotEmpty())
            {
                var addressPattern = $"%{address}%";
                query = query.Where(x => x.MatchAddressTxt != null && EF.Functions.ILike(x.MatchAddressTxt, addressPattern));
            }

            if (url != null && url.IsNotEmpty())
            {
                var urlPattern = $"%{url}%";
                query = query.Where(x => x.PlatformListingUrl != null && EF.Functions.ILike(x.PlatformListingUrl, urlPattern));
            }

            if (listingId != null && listingId.IsNotEmpty())
            {
                query = query.Where(x => x.PlatformListingNo != null && EF.Functions.ILike(x.PlatformListingNo, listingId));
            }

            if (hostName != null && hostName.IsNotEmpty())
            {
                var hostNamePattern = $"%{CommonUtils.SanitizeAndUppercaseString(hostName)}%";
                query = query.Where(x => x.EffectiveHostNm != null && EF.Functions.ILike(x.EffectiveHostNm, hostNamePattern));
            }

            if (businessLicence != null && businessLicence.IsNotEmpty())
            {
                var effectiveBusinessLicenceNo = CommonUtils.SanitizeAndUppercaseString(businessLicence);
                query = query.Where(x => x.EffectiveBusinessLicenceNo != null && x.EffectiveBusinessLicenceNo.StartsWith(effectiveBusinessLicenceNo));
            }

            if (registrationNumber != null && registrationNumber.IsNotEmpty())
            {
                var registrationPattern = $"%{registrationNumber}%";
                query = query.Where(x => x.BcRegistryNo != null && EF.Functions.ILike(x.BcRegistryNo, registrationPattern));
            }

            if (prRequirement != null)
            {
                query = query.Where(x => prRequirement.Value
                    ? x.IsPrincipalResidenceRequired == true
                    : x.IsPrincipalResidenceRequired == null || x.IsPrincipalResidenceRequired == false);
            }

            if (blRequirement != null)
            {
                query = query.Where(x => blRequirement.Value
                    ? x.IsBusinessLicenceRequired == true
                    : x.IsBusinessLicenceRequired == null || x.IsBusinessLicenceRequired == false);
            }

            if (lgId != null)
                query = query.Where(x => x.ManagingOrganizationId == lgId);
        }

        /// <summary>
        /// Applies server-side sort for the listings table using explicit OrderBy/OrderByDescending
        /// so EF translates to SQL ORDER BY (avoids client evaluation from DynamicOrderBy).
        /// </summary>
        private static IQueryable<RentalListingTableRowDto> ApplyOrderByTable(IQueryable<RentalListingTableRowDto> query, string orderBy, string direction)
        {
            var isDesc = string.Equals(direction, "desc", StringComparison.OrdinalIgnoreCase);
            var key = orderBy ?? "latestReportPeriodYm";

            return key switch
            {
                "businessLicenceNo" => isDesc
                    ? query.OrderByDescending(x => x.BusinessLicenceNo ?? "ZZZZ")
                    : query.OrderBy(x => x.BusinessLicenceNo ?? "ZZZZ"),
                "businessLicenceNoMatched" => isDesc
                    ? query.OrderByDescending(x => x.BusinessLicenceNoMatched ?? "ZZZZ")
                    : query.OrderBy(x => x.BusinessLicenceNoMatched ?? "ZZZZ"),
                "nightsBookedYtdQty" => isDesc
                    ? query.OrderByDescending(x => x.NightsBookedYtdQty ?? -1)
                    : query.OrderBy(x => x.NightsBookedYtdQty ?? -1),
                "registrationNumber" => isDesc
                    ? query.OrderByDescending(x => x.BcRegistryNo ?? "ZZZZ")
                    : query.OrderBy(x => x.BcRegistryNo ?? "ZZZZ"),
                "latestReportPeriodYm" => isDesc
                    ? query.OrderByDescending(x => x.LatestReportPeriodYm ?? DateOnly.MinValue)
                    : query.OrderBy(x => x.LatestReportPeriodYm ?? DateOnly.MinValue),
                "matchAddressTxt" => isDesc
                    ? query.OrderByDescending(x => x.MatchAddressTxt ?? "ZZZZ")
                    : query.OrderBy(x => x.MatchAddressTxt ?? "ZZZZ"),
                "platformListingNo" => isDesc
                    ? query.OrderByDescending(x => x.PlatformListingNo ?? "ZZZZ")
                    : query.OrderBy(x => x.PlatformListingNo ?? "ZZZZ"),
                "lastActionNm" => isDesc
                    ? query.OrderByDescending(x => x.LastActionNm ?? "ZZZZ")
                    : query.OrderBy(x => x.LastActionNm ?? "ZZZZ"),
                "lastActionDtm" => isDesc
                    ? query.OrderByDescending(x => x.LastActionDtm ?? DateTime.MinValue)
                    : query.OrderBy(x => x.LastActionDtm ?? DateTime.MinValue),
                _ => query.OrderByDescending(x => x.LatestReportPeriodYm ?? DateOnly.MinValue)
            };
        }

        public async Task<int> GetRentalListingsCountAsync(string? all, string? address, string? url, string? listingId, string? hostName, string? businessLicence, string? registrationNumber,
            bool? prRequirement, bool? blRequirement, long? lgId, bool recent, CancellationToken cancellationToken)
        {
            var query = GetRentalListingsTableBaseQuery();

            if (_currentUser.OrganizationType == OrganizationTypes.LG)
            {
                query = query.Where(x => x.ManagingOrganizationId == _currentUser.OrganizationId);
            }

            if (recent)
            {
                query = ApplyRecentFilterTable(query);
            }

            ApplyFiltersTable(all, address, url, listingId, hostName, businessLicence, registrationNumber, prRequirement, blRequirement, lgId, ref query);

            return await query.CountAsync(cancellationToken);
        }

        public async Task<PagedDto<RentalListingTableRowDto>> GetRentalListingsAsync(string? all, string? address, string? url, string? listingId, string? hostName, string? businessLicence, string? registrationNumber,
            bool? prRequirement, bool? blRequirement, long? lgId, bool recent, int pageSize, int pageNumber, string orderBy, string direction, bool includeTotalCount, CancellationToken cancellationToken)
        {
            var stopwatch = Stopwatch.StartNew();

            var query = GetRentalListingsTableBaseQuery();

            if (_currentUser.OrganizationType == OrganizationTypes.LG)
            {
                query = query.Where(x => x.ManagingOrganizationId == _currentUser.OrganizationId);
            }

            // Apply recent filter if requested for data retrieval
            if (recent)
            {
                query = ApplyRecentFilterTable(query);
            }
            _logger.LogInformation($"Get Rental Listings - Total Listings Fetched, Recent: {recent}, Time: {stopwatch.Elapsed.TotalSeconds} seconds");

            // Apply all other filters for data retrieval
            ApplyFiltersTable(all, address, url, listingId, hostName, businessLicence, registrationNumber, prRequirement, blRequirement, lgId, ref query);

            int? countAfterFilters = null;
            if (includeTotalCount)
            {
                countAfterFilters = await query.CountAsync(cancellationToken);
                _logger.LogInformation($"Get Rental Listings - Total Listings After Filter: {countAfterFilters}, Time: {stopwatch.Elapsed.TotalSeconds} seconds");
            }

            // Whitelist sort: only columns used by the frontend table
            if (string.IsNullOrEmpty(orderBy) || !AllowedSortColumns.Contains(orderBy))
            {
                orderBy = "latestReportPeriodYm";
                direction = "desc";
            }

            // Sort and page at DB with explicit OrderBy (server-side; no DynamicOrderBy/client eval)
            var ordered = ApplyOrderByTable(query, orderBy, direction);
            if (pageNumber <= 0) pageNumber = 1;
            var skipRecordCount = pageSize > 0 ? (pageNumber - 1) * pageSize : 0;
            var pagedQuery = pageSize > 0
                ? ordered.Skip(skipRecordCount).Take(pageSize)
                : ordered;
            var pagedList = await pagedQuery.ToListAsync(cancellationToken);

            _logger.LogInformation($"Get Rental Listings - Total Listings After Paging: {pagedList.Count}, Page: {pageNumber}, PageSize: {pageSize}, Time: {stopwatch.Elapsed.TotalSeconds} seconds");

            stopwatch.Stop();
            _logger.LogInformation($"Get Rental Listings - Final Mapping and Processing Completed, Time: {stopwatch.Elapsed.TotalSeconds} seconds");

            return new PagedDto<RentalListingTableRowDto>
            {
                SourceList = pagedList,
                PageInfo = new PageInfo
                {
                    PageNumber = pageNumber,
                    PageSize = pageSize,
                    TotalCount = countAfterFilters ?? 0,
                    OrderBy = orderBy,
                    Direction = direction,
                    ItemCount = pagedList.Count
                }
            };
        }

        internal sealed record GroupedSql(string Text, List<NpgsqlParameter> Parameters);

        internal GroupedSql BuildGroupedSql(string? all, string? address, string? url, string? listingId, string? hostName, string? businessLicence, string? registrationNumber,
            bool? prRequirement, bool? blRequirement, long? lgId, bool recent)
        {
            var shared = BuildFilteredNormalizedSql(all, address, url, listingId, hostName, businessLicence, registrationNumber, prRequirement, blRequirement, lgId, recent);
            return new GroupedSql(GroupedRentalListingSql.Grouped(shared.Text), shared.Parameters);
        }

        internal GroupedSql BuildGroupedChildrenSql(string? all, string? address, string? url, string? listingId, string? hostName, string? businessLicence, string? registrationNumber,
            bool? prRequirement, bool? blRequirement, long? lgId, bool recent, string? bcRegistryNo, string? matchAddressTxt, string? matchUnitNo, string? effectiveHostNm, string? effectiveBusinessLicenceNo)
        {
            var shared = BuildFilteredNormalizedSql(all, address, url, listingId, hostName, businessLicence, registrationNumber, prRequirement, blRequirement, lgId, recent);
            if (!string.IsNullOrWhiteSpace(bcRegistryNo))
            {
                shared.Parameters.Add(TextParameter("bc_registry_no", bcRegistryNo));
                return new GroupedSql(GroupedRentalListingSql.Children(shared.Text, true), shared.Parameters);
            }

            shared.Parameters.Add(TextParameter("match_address_txt", matchAddressTxt));
            shared.Parameters.Add(TextParameter("match_unit_no", matchUnitNo));
            shared.Parameters.Add(TextParameter("effective_host_nm", effectiveHostNm));
            shared.Parameters.Add(TextParameter("effective_business_licence_no", effectiveBusinessLicenceNo));
            return new GroupedSql(GroupedRentalListingSql.Children(shared.Text, false), shared.Parameters);
        }

        private static NpgsqlParameter TextParameter(string name, string? value) =>
            new(name, NpgsqlDbType.Text) { Value = (object?)value ?? DBNull.Value };

        private GroupedSql BuildFilteredNormalizedSql(string? all, string? address, string? url, string? listingId, string? hostName, string? businessLicence, string? registrationNumber,
            bool? prRequirement, bool? blRequirement, long? lgId, bool recent)
        {
            var parameters = new List<NpgsqlParameter>();
            var filters = new List<string> { GroupedRentalListingSql.ExcludingIncludedReport };
            void Add(string name, object value) => parameters.Add(new NpgsqlParameter(name, value));

            if (_currentUser.OrganizationType == OrganizationTypes.LG) { Add("current_lg_id", _currentUser.OrganizationId); filters.Add(GroupedRentalListingSql.CurrentLocalGovernment); }
            if (recent)
            {
                var pacific = DateUtils.ConvertUtcToPacificTime(DateTime.UtcNow);
                var target = new DateOnly(pacific.Year, pacific.Month, 1).AddMonths(-1);
                Add("target_report_month", target);
                if (pacific.Day <= 19)
                {
                    Add("fallback_report_month", target.AddMonths(-1));
                    filters.Add(GroupedRentalListingSql.RecentWithFallback);
                }
                else filters.Add(GroupedRentalListingSql.RecentTargetMonth);
            }
            if (all.IsNotEmpty()) { Add("all_pattern", $"%{all}%"); Add("sanitized_all", CommonUtils.SanitizeAndUppercaseString(all)); filters.Add(GroupedRentalListingSql.AllSearch); }
            if (address.IsNotEmpty()) { Add("address_pattern", $"%{address}%"); filters.Add(GroupedRentalListingSql.Address); }
            if (url.IsNotEmpty()) { Add("url_pattern", $"%{url}%"); filters.Add(GroupedRentalListingSql.Url); }
            if (listingId.IsNotEmpty()) { Add("listing_id", listingId); filters.Add(GroupedRentalListingSql.ListingId); }
            if (hostName.IsNotEmpty()) { Add("host_pattern", $"%{CommonUtils.SanitizeAndUppercaseString(hostName)}%"); filters.Add(GroupedRentalListingSql.HostName); }
            if (businessLicence.IsNotEmpty()) { Add("business_licence", CommonUtils.SanitizeAndUppercaseString(businessLicence)); filters.Add(GroupedRentalListingSql.BusinessLicence); }
            if (registrationNumber.IsNotEmpty()) { Add("registration_pattern", $"%{registrationNumber}%"); filters.Add(GroupedRentalListingSql.RegistrationNumber); }
            if (prRequirement != null) filters.Add(prRequirement.Value ? GroupedRentalListingSql.PrincipalResidenceRequired : GroupedRentalListingSql.PrincipalResidenceNotRequired);
            if (blRequirement != null) filters.Add(blRequirement.Value ? GroupedRentalListingSql.BusinessLicenceRequired : GroupedRentalListingSql.BusinessLicenceNotRequired);
            if (lgId != null) { Add("lg_id", lgId.Value); filters.Add(GroupedRentalListingSql.LocalGovernment); }

            return new GroupedSql(GroupedRentalListingSql.FilteredNormalized(filters), parameters);
        }

        private async Task<T> ExecuteGroupedSqlAsync<T>(GroupedSql grouped, string query, CancellationToken cancellationToken, Func<DbDataReader, T>? map = null)
        {
            await _dbContext.Database.OpenConnectionAsync(cancellationToken);
            try
            {
                await using var command = _dbContext.Database.GetDbConnection().CreateCommand();
                command.CommandText = grouped.Text + query;
                command.Parameters.AddRange(grouped.Parameters.ToArray());
                await using var reader = await command.ExecuteReaderAsync(cancellationToken);
                if (map == null)
                {
                    await reader.ReadAsync(cancellationToken);
                    return (T)Convert.ChangeType(reader.GetValue(0), typeof(T));
                }
                return map(reader);
            }
            finally { await _dbContext.Database.CloseConnectionAsync(); }
        }

        private async Task<List<RentalListingGroupSummaryDto>> GetGroupedPageAsync(GroupedSql grouped, string orderBy, string direction, int pageSize, int pageNumber, CancellationToken cancellationToken)
        {
            var pageQuery = GroupedRentalListingSql.PageQuery(orderBy, direction, pageSize);
            if (pageSize > 0)
            {
                grouped.Parameters.Add(new NpgsqlParameter("page_size", pageSize));
                grouped.Parameters.Add(new NpgsqlParameter("page_offset", (Math.Max(pageNumber, 1) - 1) * pageSize));
            }

            return await ExecuteGroupedSqlAsync(grouped, pageQuery, cancellationToken,
                reader =>
                {
                    var page = new List<RentalListingGroupSummaryDto>();
                    while (reader.Read())
                    {
                        T? Value<T>(string name) => reader.IsDBNull(reader.GetOrdinal(name)) ? default : reader.GetFieldValue<T>(reader.GetOrdinal(name));
                        var host = Value<string>("effective_host_nm");
                        var primaryHost = Value<string>("primary_host_full_nm");
                        page.Add(new RentalListingGroupSummaryDto
                        {
                            ListingCount = Value<int>("listing_count"), BcRegistryNo = Value<string>("bc_registry_no"),
                            EffectiveBusinessLicenceNo = Value<string>("effective_business_licence_no"), EffectiveHostNm = host,
                            PrimaryHostNm = string.IsNullOrWhiteSpace(primaryHost) ? host : primaryHost,
                            MatchAddressTxt = Value<string>("match_address_txt"), MatchUnitNo = Value<string>("match_unit_no"),
                            NightsBookedYtdQty = Value<int>("nights_booked_ytd_qty"), BusinessLicenceNo = Value<string>("business_licence_no"),
                            LastActionNm = Value<string>("last_action_nm"), LastActionDtm = ReadNullableDateTime(reader, "last_action_dtm"),
                            LatestReportPeriodYm = Value<DateOnly>("latest_report_period_ym"), BusinessLicenceId = ReadNullableInt64(reader, "business_licence_id"),
                            BusinessLicenceExpiryDt = ReadNullableDateOnly(reader, "business_licence_expiry_dt"), LicenceStatusType = Value<string>("licence_status_type"),
                            HasLgBusinessLicences = Value<bool>("has_lg_business_licences"),
                            AnchorRentalListingId = Value<long>("anchor_rental_listing_id")
                        });
                    }
                    return page;
                });
        }

        /// <summary>
        /// Null action timestamps stay null. <c>Value&lt;DateTime&gt;</c> returned <see cref="DateTime.MinValue"/> for DBNull.
        /// </summary>
        internal static DateTime? ReadNullableDateTime(DbDataReader reader, string name)
        {
            var ordinal = reader.GetOrdinal(name);
            return reader.IsDBNull(ordinal) ? null : reader.GetFieldValue<DateTime>(ordinal);
        }

        internal static long? ReadNullableInt64(DbDataReader reader, string name)
        {
            var ordinal = reader.GetOrdinal(name);
            return reader.IsDBNull(ordinal) ? null : reader.GetFieldValue<long>(ordinal);
        }

        internal static DateOnly? ReadNullableDateOnly(DbDataReader reader, string name)
        {
            var ordinal = reader.GetOrdinal(name);
            return reader.IsDBNull(ordinal) ? null : reader.GetFieldValue<DateOnly>(ordinal);
        }

        public async Task<int> GetGroupedRentalListingsCountAsync(string? all, string? address, string? url, string? listingId, string? hostName, string? businessLicence, string? registrationNumber,
            bool? prRequirement, bool? blRequirement, long? lgId, bool recent, CancellationToken cancellationToken)
        {
            return await ExecuteGroupedSqlAsync<int>(
                BuildGroupedSql(all, address, url, listingId, hostName, businessLicence, registrationNumber, prRequirement, blRequirement, lgId, recent),
                GroupedRentalListingSql.CountQuery, cancellationToken);
        }

        public async Task<PagedDto<RentalListingGroupSummaryDto>> GetGroupedRentalListingsPagedAsync(string? all, string? address, string? url, string? listingId, string? hostName, string? businessLicence, string? registrationNumber,
            bool? prRequirement, bool? blRequirement, long? lgId, bool recent, int pageSize, int pageNumber, string orderBy, string direction, bool includeTotalCount, CancellationToken cancellationToken)
        {
            if (string.IsNullOrEmpty(orderBy) || !GroupedAllowedSortColumns.Contains(orderBy))
            {
                orderBy = "latestReportPeriodYm";
                direction = "desc";
            }

            pageNumber = Math.Max(pageNumber, 1);
            var page = await GetGroupedPageAsync(
                BuildGroupedSql(all, address, url, listingId, hostName, businessLicence, registrationNumber, prRequirement, blRequirement, lgId, recent),
                orderBy, direction, pageSize, pageNumber, cancellationToken);
            var total = includeTotalCount
                ? await GetGroupedRentalListingsCountAsync(all, address, url, listingId, hostName, businessLicence, registrationNumber, prRequirement, blRequirement, lgId, recent, cancellationToken)
                : 0;

            if (page.Count > 0)
            {
                await ApplyHostMultiplePropertiesAsync(page, cancellationToken);
            }

            return new PagedDto<RentalListingGroupSummaryDto>
            {
                SourceList = page,
                PageInfo = new PageInfo
                {
                    PageNumber = pageNumber,
                    PageSize = pageSize,
                    TotalCount = includeTotalCount ? total : 0,
                    OrderBy = orderBy,
                    Direction = direction,
                    ItemCount = page.Count
                }
            };
        }

        /// <summary>
        /// Expand: same filtered and normalized CTEs as the parent group, then the registration or no-registration key. No aggregation and no paging.
        /// </summary>
        public Task<List<RentalListingTableRowDto>> GetGroupedListingChildrenAsync(string? all, string? address, string? url, string? listingId, string? hostName, string? businessLicence, string? registrationNumber,
            bool? prRequirement, bool? blRequirement, long? lgId, bool recent, string? bcRegistryNo, string? matchAddressTxt, string? matchUnitNo, string? effectiveHostNm, string? effectiveBusinessLicenceNo, CancellationToken cancellationToken)
        {
            return ExecuteGroupedSqlAsync(
                BuildGroupedChildrenSql(all, address, url, listingId, hostName, businessLicence, registrationNumber, prRequirement, blRequirement, lgId, recent,
                    bcRegistryNo, matchAddressTxt, matchUnitNo, effectiveHostNm, effectiveBusinessLicenceNo),
                "",
                cancellationToken,
                ReadGroupedChildRows);
        }

        private static List<RentalListingTableRowDto> ReadGroupedChildRows(DbDataReader reader)
        {
            var rows = new List<RentalListingTableRowDto>();
            while (reader.Read())
            {
                T? Value<T>(string name) => reader.IsDBNull(reader.GetOrdinal(name)) ? default : reader.GetFieldValue<T>(reader.GetOrdinal(name));
                rows.Add(new RentalListingTableRowDto
                {
                    RentalListingId = Value<long>("rental_listing_id"),
                    LatestReportPeriodYm = Value<DateOnly>("latest_report_period_ym"),
                    BcRegistryNo = Value<string>("bc_registry_no"),
                    MatchAddressTxt = Value<string>("match_address_txt"),
                    MatchScoreAmt = Value<short>("match_score_amt"),
                    IsMatchVerified = Value<bool>("is_match_verified"),
                    IsMatchCorrected = Value<bool>("is_match_corrected"),
                    IsChangedAddress = Value<bool>("is_changed_address"),
                    NightsBookedYtdQty = Value<short>("nights_booked_qty"),
                    BusinessLicenceNo = Value<string>("listing_business_licence_no"),
                    BusinessLicenceNoMatched = Value<string>("matched_business_licence_no"),
                    IsChangedBusinessLicence = Value<bool>("is_changed_business_licence"),
                    BusinessLicenceId = ReadNullableInt64(reader, "business_licence_id"),
                    LicenceStatusType = Value<string>("licence_status_type"),
                    HasLgBusinessLicences = Value<bool>("has_lg_business_licences"),
                    LastActionNm = Value<string>("last_action_nm"),
                    LastActionDtm = ReadNullableDateTime(reader, "last_action_dtm"),
                    PlatformListingNo = Value<string>("platform_listing_no"),
                    PlatformListingUrl = Value<string>("platform_listing_url"),
                    OfferingOrganizationNm = Value<string>("offering_organization_nm"),
                    ListingStatusType = Value<string>("listing_status_type"),
                    TakeDownReason = Value<string>("takedown_reason"),
                    IsLgTransferred = Value<bool>("is_lg_transferred"),
                    IsTakenDown = Value<bool>("is_taken_down")
                });
            }
            return rows;
        }

        private async Task ApplyHostMultiplePropertiesAsync(List<RentalListingGroupSummaryDto> page, CancellationToken cancellationToken)
        {
            var normalized = page
                .Select(s => s.EffectiveHostNm)
                .Where(h => !string.IsNullOrEmpty(h))
                .Select(h => h!)
                .Distinct(StringComparer.Ordinal)
                .ToList();

            if (normalized.Count == 0)
            {
                return;
            }

            var limitToCurrentLocalGovernment = _currentUser.OrganizationType == OrganizationTypes.LG;
            var parameters = new List<NpgsqlParameter>
            {
                new("hosts", NpgsqlDbType.Array | NpgsqlDbType.Text) { Value = normalized.ToArray() }
            };
            if (limitToCurrentLocalGovernment)
            {
                parameters.Add(new NpgsqlParameter("current_lg_id", _currentUser.OrganizationId));
            }

            var multiple = await ExecuteGroupedSqlAsync(
                new GroupedSql(GroupedRentalListingSql.HostMultipleProperties(limitToCurrentLocalGovernment), parameters),
                "",
                cancellationToken,
                reader =>
                {
                    var hosts = new List<string>();
                    while (reader.Read()) hosts.Add(reader.GetFieldValue<string>(0));
                    return hosts;
                });

            var flags = normalized.ToDictionary(h => h, _ => false, StringComparer.Ordinal);
            foreach (var host in multiple) flags[host] = true;
            foreach (var row in page)
            {
                if (row.EffectiveHostNm != null && flags.TryGetValue(row.EffectiveHostNm, out var multi))
                {
                    row.HasMultipleProperties = multi;
                }
            }
        }

        public async Task<int> CountHostListingsAsync(string hostName, CancellationToken cancellationToken)
        {
            var query = GetRentalListingsTableBaseQuery();

            if (_currentUser.OrganizationType == OrganizationTypes.LG)
            {
                query = query.Where(x => x.ManagingOrganizationId == _currentUser.OrganizationId);
            }

            return await query
                .Where(x => x.EffectiveHostNm == hostName)
                .Select(x => new { x.EffectiveBusinessLicenceNo, x.EffectiveHostNm, x.MatchAddressTxt })
                .Distinct()
                .CountAsync(cancellationToken);
        }

        public async Task<RentalListingViewDto?> GetRentalListingAsync(long rentalListingId, bool loadHistory, CancellationToken cancellationToken)
        {
            var listing = await _dbSet
                .Where(x => x.RentalListingId == rentalListingId)
                .Select(RentalListingViewDto.Projection)
                .FirstOrDefaultAsync(cancellationToken);

            if (listing == null) return listing;

            if (_currentUser.OrganizationType != OrganizationTypes.BCGov && listing.ManagingOrganizationId != _currentUser.OrganizationId)
            {
                return null;
            }

            listing.LastActionDtm = listing.LastActionDtm == null ? null : DateUtils.ConvertUtcToPacificTime(listing.LastActionDtm.Value);

            // Override LastActionNm if takedown reason is "Invalid Registration"
            if (listing.TakeDownReason == TakeDownReasonStatus.InvalidRegistration)
            {
                listing.LastActionNm = "Reg Check Failed";
            }

            listing.Hosts = await _dbContext.DssRentalListingContacts
                .Where(x => x.ContactedThroughRentalListingId == listing.RentalListingId)
                .Select(RentalListingContactDto.Projection)
                .ToListAsync(cancellationToken);

            if (!loadHistory) return listing;

            // Get the existing listing history from the database
            var existingHistory = await
                _dbContext.DssRentalListings
                .Include(x => x.IncludingRentalListingReport)
                .Where(x => x.PlatformListingNo == listing.PlatformListingNo && x.OfferingOrganizationId == listing.OfferingOrganizationId && x.DerivedFromRentalListingId == null)
                .Select(x => new ListingHistoryDto {
                    ReportPeriodYM = x.IncludingRentalListingReport!.ReportPeriodYm!.ToString("yyyy-MM"),
                    NightsBookedQty = x.NightsBookedQty,
                    SeparateReservationsQty = x.SeparateReservationsQty
                }).ToListAsync(cancellationToken);

            // If there's history, fill in missing months
            if (existingHistory.Any())
            {
                // Create a dictionary for quick lookup
                var historyDict = existingHistory.ToDictionary(x => x.ReportPeriodYM);

                // Get the date range
                var sortedHistory = existingHistory.OrderBy(x => x.ReportPeriodYM).ToList();
                var earliestDate = DateOnly.ParseExact(sortedHistory.First().ReportPeriodYM, "yyyy-MM", null);
                var latestDate = DateOnly.ParseExact(sortedHistory.Last().ReportPeriodYM, "yyyy-MM", null);

                // Generate all months between earliest and latest
                var allMonths = new List<ListingHistoryDto>();
                var currentMonth = earliestDate;

                while (currentMonth <= latestDate)
                {
                    var periodKey = currentMonth.ToString("yyyy-MM");
                    
                    if (historyDict.TryGetValue(periodKey, out var existingEntry))
                    {
                        allMonths.Add(existingEntry);
                    }
                    else
                    {
                        // Add missing month with -1 values
                        allMonths.Add(new ListingHistoryDto
                        {
                            ReportPeriodYM = periodKey,
                            NightsBookedQty = -1,
                            SeparateReservationsQty = -1
                        });
                    }

                    currentMonth = currentMonth.AddMonths(1);
                }

                listing.ListingHistory = allMonths.OrderByDescending(x => x.ReportPeriodYM).ToList();
            }
            else
            {
                listing.ListingHistory = existingHistory;
            }

            listing.ActionHistory = (await
                _dbContext.DssRentalListingActions
                    .Include(x => x.InitiatingUserIdentity)
                    .Where(x => x.RentalListingId == listing.RentalListingId)
                    .OrderByDescending(x => x.ActionDtm)
                    .ThenByDescending(x => x.RentalListingActionId)
                    .Select(x => new ActionHistoryDto
                    {
                        Action = x.ActionLongNm,
                        ActionShortNm = x.ActionShortNm,
                        ListingActionType = x.ListingActionType,
                        Date = DateUtils.ConvertUtcToPacificTime(x.ActionDtm),
                        TakedownReason = x.TakedownReason,
                        FirstName = x.InitiatingUserIdentity == null ? "" : x.InitiatingUserIdentity.GivenNm,
                        LastName = x.InitiatingUserIdentity == null ? "" : x.InitiatingUserIdentity.FamilyNm
                    })
                    .ToListAsync(cancellationToken));

            foreach (var action in listing.ActionHistory)
            {
                var fullName = CommonUtils.GetFullName(action.FirstName ?? "", action.LastName ?? "");
                action.User = fullName == "" ? "System" : fullName;
            }

            listing.AddressChangeHistory = await GetAddressChangeHistoryAsync(rentalListingId, cancellationToken);

            listing.BizLicenceInfo = await _dbContext.DssBusinessLicences
                .Where(x => x.BusinessLicenceId == listing.BusinessLicenceId)
                .Select(BizLicenceDto.Projection)
                .FirstOrDefaultAsync(cancellationToken);

            return listing;
        }

        public async Task<RentalListingForTakedownDto?> GetRentalListingForTakedownActionAsync(long rentalListingId, bool includeHostEmail, CancellationToken cancellationToken)
        {
            var listing = await GetRentalListingForTakedownDtoAsync(rentalListingId, cancellationToken);
            if (listing == null) return null;

            if (includeHostEmail)
            {
                listing.HostEmails = await GetHostEmailsAsync(rentalListingId, cancellationToken);
            }

            (listing.PlatformEmails, listing.ProvidingPlatformId) = await GetPlatformEmailsAsync(listing.OfferingPlatformId, cancellationToken);

            return listing;
        }

        private async Task<RentalListingForTakedownDto?> GetRentalListingForTakedownDtoAsync(long rentalListingId, CancellationToken cancellationToken)
        {
            return await _dbContext.DssRentalListingVws
                .Where(x => x.RentalListingId == rentalListingId)
                .Select(x => new RentalListingForTakedownDto
                {
                    RentalListingId = rentalListingId,
                    PlatformListingNo = x.PlatformListingNo ?? "",
                    PlatformListingUrl = x.PlatformListingUrl,
                    OrganizationCd = x.OfferingOrganizationCd ?? "",
                    OfferingPlatformId = x.OfferingOrganizationId ?? 0,
                    LocalGovernmentId = x.ManagingOrganizationId ?? 0,
                    IsTakedownActionSuspended = x.IsTakedownActionSuspended
                })
                .FirstOrDefaultAsync(cancellationToken);
        }

        private async Task<List<string>> GetHostEmailsAsync(long rentalListingId, CancellationToken cancellationToken)
        {
            var emails = await _dbContext.DssRentalListingContacts
                .Where(x => x.ContactedThroughRentalListingId == rentalListingId && x.EmailAddressDsc != null)
                .Select(x => x.EmailAddressDsc)
                .ToListAsync(cancellationToken);

            var hostEmails = new List<string>();
            
            foreach (var email in emails)
            {
                if (email != null)
                {
                    hostEmails.Add(email);
                }
            }

            return hostEmails;
        }

        private async Task<(List<string>, long)> GetPlatformEmailsAsync(long platformId, CancellationToken cancellationToken)
        {
            var platform = await _dbContext.DssOrganizations
                .Include(x => x.DssOrganizationContactPeople)
                .Include(x => x.ManagingOrganization)
                    .ThenInclude(x => x.DssOrganizationContactPeople)
                .FirstAsync(x => x.OrganizationId == platformId, cancellationToken);

            var platformEmails = platform.ManagingOrganization == null
                ? platform.DssOrganizationContactPeople
                    .Where(x => x.IsPrimary == true && x.EmailMessageType == EmailMessageTypes.NoticeOfTakedown && x.EmailAddressDsc != null)
                    .Select(x => x.EmailAddressDsc)
                : platform.ManagingOrganization.DssOrganizationContactPeople
                    .Where(x => x.IsPrimary == true && x.EmailMessageType == EmailMessageTypes.NoticeOfTakedown && x.EmailAddressDsc != null)
                    .Select(x => x.EmailAddressDsc);

            var providingPlatformId = platform.ManagingOrganization == null ? platform.OrganizationId : platform.ManagingOrganizationId ?? 0;

            return (platformEmails.ToList(), providingPlatformId);
        }

        public async Task<List<long>> GetRentalListingIdsToExport()
        {
            return await _dbSet
                .OrderBy(x => x.ManagingOrganizationId)
                .ThenBy(x => x.IsPrincipalResidenceRequired)
                .Select(x => x.RentalListingId ?? 0)
                .ToListAsync();
        }

        public async Task<RentalListingExportDto?> GetRentalListingToExport(long rentalListingId)
        {
            var listing = await _dbSet
                .Where(x => x.RentalListingId == rentalListingId)
                .Select(RentalListingExportDto.Projection)
                .FirstAsync();

            // Override LastActionNm if takedown reason is "Invalid Registration"
            if (listing.TakeDownReason == TakeDownReasonStatus.InvalidRegistration)
            {
                listing.LastActionNm = "Reg Check Failed";
            }

            await LoadHistoryFields(listing);

            await LoadPropertyHostsFields(listing);

            await LoadActionsFields(listing);

            return listing;
        }

        private async Task LoadActionsFields(RentalListingExportDto listing)
        {
            var actions = await _dbContext.DssRentalListingActions
                .Where(x => x.RentalListingId == listing.RentalListingId)
                .OrderByDescending(x => x.ActionDtm)
                .ThenByDescending(x => x.RentalListingActionId)
                .Skip(1)
                .Take(2)
                .Select(x => new
                {
                    x.ActionDtm,
                    x.ActionLongNm
                })
                .ToListAsync();

            switch (actions.Count)
            {
                case 2:
                    listing.LastActionDtm1 = actions[0].ActionDtm;
                    listing.LastActionNm1 = actions[0].ActionLongNm;
                    listing.LastActionDtm2 = actions[1].ActionDtm;
                    listing.LastActionNm2 = actions[1].ActionLongNm;
                    break;
                case 1:
                    listing.LastActionDtm1 = actions[0].ActionDtm;
                    listing.LastActionNm1 = actions[0].ActionLongNm;
                    break;
            }
        }

        private async Task LoadHistoryFields(RentalListingExportDto listing)
        {
            var reportMonths = GetLast12ReportMonths();
            var listingHistory = await _dbContext.DssRentalListings
                .Where(x => x.OfferingOrganizationId == listing.OfferingOrganizationId
                    && x.PlatformListingNo == listing.PlatformListingNo
                    && x.IncludingRentalListingReportId != null
                    && reportMonths.Contains(x.IncludingRentalListingReport.ReportPeriodYm))
                .Select(x => new
                {
                    x.IncludingRentalListingReport.ReportPeriodYm,
                    x.NightsBookedQty,
                    x.SeparateReservationsQty
                })
                .ToListAsync();

            var historyDict = listingHistory
                .GroupBy(x => x.ReportPeriodYm)
                .ToDictionary(g => g.Key, g => g.First()); // Use the first entry in case of duplicates

            for (int i = 0; i < reportMonths.Length; i++)
            {
                if (historyDict.TryGetValue(reportMonths[i], out var history))
                {
                    RentalListingExportDto.NightsBookedSetters[i](listing, history.NightsBookedQty);
                    RentalListingExportDto.SeparateReservationsSetters[i](listing, history.SeparateReservationsQty);
                }
            }
        }

        private async Task LoadPropertyHostsFields(RentalListingExportDto listing)
        {
            var listingContacts = await _dbContext.DssRentalListingContacts
                .Where(x => x.ContactedThroughRentalListingId == listing.RentalListingId)
                .Select(x => new
                {
                    x.IsPropertyOwner,
                    x.ListingContactNbr,
                    x.FullNm,
                    x.EmailAddressDsc,
                    x.PhoneNo,
                    x.FullAddressTxt
                })
                .ToListAsync();

            var propertyHosts = new[]
            {
                listingContacts.FirstOrDefault(x => x.IsPropertyOwner),
                listingContacts.FirstOrDefault(x => !x.IsPropertyOwner && x.ListingContactNbr == 1),
                listingContacts.FirstOrDefault(x => !x.IsPropertyOwner && x.ListingContactNbr == 2),
                listingContacts.FirstOrDefault(x => !x.IsPropertyOwner && x.ListingContactNbr == 3),
                listingContacts.FirstOrDefault(x => !x.IsPropertyOwner && x.ListingContactNbr == 4),
                listingContacts.FirstOrDefault(x => !x.IsPropertyOwner && x.ListingContactNbr == 5)
            };

            for (int i = 0; i < propertyHosts.Length; i++)
            {
                var host = propertyHosts[i];
                if (host != null)
                {
                    RentalListingExportDto.PropertyHostNameSetters[i](listing, host.FullNm);
                    RentalListingExportDto.PropertyHostEmailSetters[i](listing, host.EmailAddressDsc);
                    RentalListingExportDto.PropertyHostPhoneNumberSetters[i](listing, host.PhoneNo);
                    RentalListingExportDto.PropertyHostMailingAddressSetters[i](listing, host.FullAddressTxt);
                }
            }
        }

        private DateOnly[] GetLast12ReportMonths()
        {
            var today = DateTime.UtcNow;
            var currentMonth = new DateOnly(today.Year, today.Month, 1);
            var reportMonths = new DateOnly[12];

            for (var i = 0; i < 12; i++)
            {
                reportMonths[i] = currentMonth.AddMonths(-1 * (i + 1));
            }

            return reportMonths;
        }


        public async Task<DssRentalListingExtract> GetOrCreateRentalListingExtractByOrgId(long organizationId)
        {
            var extract = await _dbContext.DssRentalListingExtracts.FirstOrDefaultAsync(x => x.FilteringOrganizationId == organizationId);

            if (extract == null)
            {
                extract = new DssRentalListingExtract
                {
                    FilteringOrganizationId = organizationId,
                    IsPrRequirementFiltered = false,
                    UpdUserGuid = Guid.Empty,
                };

                _dbContext.DssRentalListingExtracts.Add(extract);
            }

            return extract;
        }

        public async Task<DssRentalListingExtract> GetOrCreateRentalListingExtractByExtractNm(string name)
        {
            var extract = await _dbContext.DssRentalListingExtracts.FirstOrDefaultAsync(x => x.RentalListingExtractNm == name);

            if (extract == null)
            {
                extract = new DssRentalListingExtract
                {
                    RentalListingExtractNm = name,
                    IsPrRequirementFiltered = false,
                    UpdUserGuid = Guid.Empty,
                };

                _dbContext.DssRentalListingExtracts.Add(extract);
            }

            return extract;
        }
        public async Task<RentalListingExtractDto?> GetRetalListingExportAsync(long extractId, CancellationToken cancellationToken)
        {
            return await _dbContext.DssRentalListingExtracts
                .Where(x => x.RentalListingExtractId == extractId)
                .Select(RentalListingExtractDto.ProjectionWithSourceBin)
                .FirstOrDefaultAsync(cancellationToken);
        }

        public async Task<RentalListingExtractDto?> GetRetalListingExportByNameAsync(string extractName, CancellationToken cancellationToken)
        {
            return await _dbContext.DssRentalListingExtracts
                .Where(x => x.RentalListingExtractNm == extractName)
                .Select(RentalListingExtractDto.ProjectionWithSourceBin)
                .FirstOrDefaultAsync(cancellationToken);
        }

        public async Task<List<RentalListingExtractDto>> GetRetalListingExportsAsync(CancellationToken cancellationToken)
        {
            var query = _dbContext.DssRentalListingExtracts.AsQueryable();

            if (_currentUser.OrganizationType == OrganizationTypes.LG)
            {
                var organizationId = _currentUser.OrganizationId;
                query = query.Where(x => x.FilteringOrganizationId == organizationId);
            }
            else
            {
                query = query.Where(x => x.FilteringOrganizationId == null);
            }

            // Use the generated projection, which intentionally excludes SourceBin so the list doesn't load every extract's blob.
            return await query
                .Select(RentalListingExtractDto.Projection)
                .ToListAsync(cancellationToken);
        }

        public async Task ConfirmAddressAsync(long rentalListingId, CancellationToken cancellationToken)
        {
            var listing = await _dbContext
                .DssRentalListings
                .Include(x => x.LocatingPhysicalAddress)
                .FirstAsync(x => x.RentalListingId == rentalListingId, cancellationToken);

            var newAddress = CopyEntityValues(listing.LocatingPhysicalAddress);

            newAddress.PhysicalAddressId = 0;
            newAddress.IsMatchVerified = true;
            newAddress.IsMatchCorrected = null;
            newAddress.IsChangedOriginalAddress = null;
            newAddress.IsSystemProcessing = true;

            newAddress.ReplacingPhysicalAddressId = listing.LocatingPhysicalAddressId;

            listing.LocatingPhysicalAddress = newAddress;

            _dbContext.Entry(listing.LocatingPhysicalAddress).State = EntityState.Detached;
            _dbContext.Entry(newAddress).State = EntityState.Added;
        }

        public async Task<List<AddressChangeHistoryDto>> GetAddressChangeHistoryAsync(long rentalListingId, CancellationToken cancellationToken)
        {
            var history = new List<AddressChangeHistoryDto>();
            var listing = await _dbContext.DssRentalListings
                .Include(x => x.LocatingPhysicalAddress)
                .FirstOrDefaultAsync(x => x.RentalListingId == rentalListingId, cancellationToken);

            if (listing?.LocatingPhysicalAddress == null)
                return history;

            var addressIds = new HashSet<long>();
            await BuildAddressHistoryRecursivelyAsync(listing.LocatingPhysicalAddress, history, addressIds, cancellationToken);
            return history.OrderByDescending(x => x.Date).ToList();
        }

        private async Task BuildAddressHistoryRecursivelyAsync(DssPhysicalAddress address, List<AddressChangeHistoryDto> history, HashSet<long> processedAddressIds, CancellationToken cancellationToken)
        {
            if (address == null || !processedAddressIds.Add(address.PhysicalAddressId))
                return;

            var addressDto = new AddressChangeHistoryDto
            {
                Type = GetAddressHistoryType(address),
                PlatformAddress = address.OriginalAddressTxt,
                BestMatchAddress = address.MatchAddressTxt ?? "",
                Date = DateUtils.ConvertUtcToPacificTime(address.UpdDtm),
                User = await GetUserNameAsync(address.UpdUserGuid, cancellationToken)
            };

            history.Add(addressDto);

            if (address.ReplacingPhysicalAddressId.HasValue)
            {
                var previousAddress = await _dbContext.DssPhysicalAddresses
                    .FirstOrDefaultAsync(a => a.PhysicalAddressId == address.ReplacingPhysicalAddressId, cancellationToken);
                await BuildAddressHistoryRecursivelyAsync(previousAddress, history, processedAddressIds, cancellationToken);
            }
        }

        private async Task<string> GetUserNameAsync(Guid? userGuid, CancellationToken cancellationToken)
        {
            if (userGuid == null || userGuid == Guid.Empty)
                return "System";

            var user = await _userRepo.GetUserByGuidAsync(userGuid.Value, cancellationToken);
            return user == null ? "System" : CommonUtils.GetFullName(user.GivenNm ?? "", user.FamilyNm ?? "");
        }

        private string GetAddressHistoryType(DssPhysicalAddress address)
        {
            if (address == null)
                return "Unknown";

            if (address.IsChangedOriginalAddress != null && address.IsChangedOriginalAddress.Value)
                return "Platform Data";

            if (address.IsMatchVerified != null && address.IsMatchVerified.Value)
                return "User Confirmation";

            if (address.IsMatchCorrected != null && address.IsMatchCorrected.Value)
                return "User Edit";

            return "Platform Data";
        }

        public async Task<DssRentalListing> UpdateAddressAsync(UpdateListingAddressDto dto, CancellationToken cancellationToken)
        {
            var listing = await _dbContext
                .DssRentalListings
                .Include(x => x.LocatingPhysicalAddress)
                .FirstAsync(x => x.RentalListingId == dto.RentalListingId, cancellationToken);

            var newAddress = CopyEntityValues(listing.LocatingPhysicalAddress);

            newAddress.PhysicalAddressId = 0;
            newAddress.IsMatchVerified = null;
            newAddress.IsMatchCorrected = null;
            newAddress.IsChangedOriginalAddress = null;
            newAddress.IsSystemProcessing = true;

            newAddress.ReplacingPhysicalAddressId = listing.LocatingPhysicalAddressId;

            listing.LocatingPhysicalAddress = newAddress;

            _dbContext.Entry(listing.LocatingPhysicalAddress).State = EntityState.Detached;
            _dbContext.Entry(newAddress).State = EntityState.Added;

            return listing;
        }

        public DateTime GetLatestRentalListingExportTime()
        {
            if (_dbContext.DssRentalListingExtracts.Any())
            {
                return _dbContext.DssRentalListingExtracts.Max(x => x.UpdDtm);
            }
            else
            {
                return DateTime.UtcNow.AddDays(-1);
            }
        }

        public async Task<bool> ListingDataToProcessExists()
        {
            return await _dbContext.DssUploadLines
                .AnyAsync(x => x.IncludingUploadDelivery.UploadDeliveryType == UploadDeliveryTypes.ListingData && x.IsProcessed == false);                
        }


        public async Task LinkBizLicenceAsync(long rentalListingId, long licenceId, CancellationToken cancellationToken)
        {
            //assume they exist - validated already
            var licence = await _dbContext.DssBusinessLicences.FirstAsync(x => x.BusinessLicenceId == licenceId, cancellationToken);
            var listing = await _dbContext.DssRentalListings.FirstAsync(x => x.RentalListingId == rentalListingId, cancellationToken);

            var blFromLg = CommonUtils.SanitizeAndUppercaseString(licence.BusinessLicenceNo);
            var blFromPlatform = CommonUtils.SanitizeAndUppercaseString(listing.BusinessLicenceNo);

            listing.GoverningBusinessLicenceId = licenceId;
            listing.EffectiveBusinessLicenceNo = blFromLg;
            listing.IsChangedBusinessLicence = blFromLg != blFromPlatform;
        }

        public async Task UnLinkBizLicenceAsync(long rentalListingId, CancellationToken cancellationToken)
        {
            //assume it exists - validated already
            var listing = await _dbContext.DssRentalListings
                .FirstAsync(x => x.RentalListingId == rentalListingId, cancellationToken);

            if (listing.GoverningBusinessLicenceId == null)
                return;

            listing.GoverningBusinessLicenceId = null;
            listing.EffectiveBusinessLicenceNo = CommonUtils.SanitizeAndUppercaseString(listing.BusinessLicenceNo);
            listing.IsChangedBusinessLicence = true;
        }

        public async Task<bool> DismissIdUpdatedStatusAsync(long rentalListingId, CancellationToken cancellationToken)
        {
            var listing = await _dbContext.DssRentalListings
                .FirstOrDefaultAsync(x => x.RentalListingId == rentalListingId, cancellationToken);

            if (listing == null || listing.ListingStatusType != "U")
                return false;

            listing.ListingStatusType = "A";
            return true;
        }

        public async Task ResetLgTransferFlag()
        {
            var sql = "UPDATE dss_rental_listing SET is_lg_transferred = null, lg_transfer_dtm = null WHERE lg_transfer_dtm <= @twomonth";

            var parameters = new List<NpgsqlParameter>
            {
                new NpgsqlParameter("@twomonth", NpgsqlTypes.NpgsqlDbType.Date)
                {
                    Value = DateTime.UtcNow.Date.AddMonths(-2)
                },
            };

            var rowsAffected = await _dbContext.Database.ExecuteSqlRawAsync(sql, parameters.ToArray());

            if (rowsAffected > 0)
                _logger.LogInformation("{RowsAffected} rental listings had the lg_transfer_dtm and is_lg_transferred fields reset.", rowsAffected);
        }
    }
}
