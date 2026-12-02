using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StrDss.Common;
using StrDss.Data.Entities;
using StrDss.Model;
using System.Diagnostics;

namespace StrDss.Data.Repositories
{
    public interface IUploadDeliveryRepository
    {
        Task<bool> IsDuplicateRentalReportUploadAsync(DateOnly? periodYm, long orgId, string hashValue, CancellationToken cancellationToken);
        Task AddUploadDeliveryAsync(DssUploadDelivery upload, CancellationToken cancellationToken);
        Task<DssUploadDelivery?> GetUploadToProcessAsync(string reportType);
        Task<DssUploadDelivery?> GetNonTakedownUploadToProcessAsync();
        Task<DssUploadDelivery[]> GetUploadsToProcessForOneYearAsync(string reportType);
        Task<DssUploadDelivery?> GetRentalListingUploadWithErrorsAsync(long uploadId, CancellationToken cancellationToken);
        Task<DssUploadLine?> GetUploadLineAsync(long uploadId, string orgCd, string listingId);
        Task<List<UploadLineToProcess>> GetUploadLinesToProcessAsync(long uploadId);
        Task<List<DssUploadLine>> GetUploadLineEntitiesToProcessAsync(long uploadId);
        Task<long[]> GetUploadLineIdsWithErrorsAsync(long uploadId, bool fullData, CancellationToken cancellationToken);
        Task<UploadLineError> GetUploadLineWithErrorAsync(long lineId, CancellationToken cancellationToken);
        Task<bool> UploadHasErrors(long uploadId);
        Task<int> GetTotalNumberOfUploadLines(long uploadId);
        Task<PagedDto<UploadHistoryViewDto>> GetUploadHistoryAsync(long? orgId, int pageSize, int pageNumber, string orderBy, string direction, string[] reportTypes, CancellationToken cancellationToken);
        Task<DssRentalUploadHistoryView?> GetRentalListingUpload(long deliveryId);
        Task<DssUploadDelivery?> GetUploadDeliveryAsync(long uploadId, CancellationToken cancellationToken);
    }

    internal class UploadDeliveryRepository : RepositoryBase<DssUploadDelivery>, IUploadDeliveryRepository
    {
        public UploadDeliveryRepository(DssDbContext dbContext, ICurrentUser currentUser, ILogger<StrDssLogger> logger) 
            : base(dbContext, currentUser, logger)
        {
        }

        public async Task AddUploadDeliveryAsync(DssUploadDelivery upload, CancellationToken cancellationToken)
        {
            await _dbSet.AddAsync(upload, cancellationToken);
        }

        public async Task<bool> IsDuplicateRentalReportUploadAsync(DateOnly? periodYm, long orgId, string hashValue, CancellationToken cancellationToken)
        {
            return await _dbSet
                .AnyAsync(x => x.ReportPeriodYm == periodYm && x.ProvidingOrganizationId == orgId && x.SourceHashDsc == hashValue, cancellationToken);
        }

        public async Task<DssUploadDelivery?> GetUploadToProcessAsync(string reportType)
        {
            return await _dbSet
                .Include(x => x.ProvidingOrganization)
                .Where(x => x.DssUploadLines.Any(line => !line.IsProcessed) && x.UploadDeliveryType == reportType)
                .OrderBy(x => x.ProvidingOrganizationId) 
                    .ThenBy(x => x.ReportPeriodYm)
                        .ThenBy(x => x.UpdDtm) //Users can upload the same listing multiple times. The processing of these listings follows a first-come, first-served approach.
                .FirstOrDefaultAsync();
        }

        public async Task<DssUploadDelivery?> GetNonTakedownUploadToProcessAsync()
        {
            return await _dbSet
                .Include(x => x.ProvidingOrganization)
                .Where(x => x.UploadDeliveryType != UploadDeliveryTypes.TakedownData && x.DssUploadLines.Any(line => !line.IsProcessed))
                .OrderBy(x => x.UpdDtm)
                .FirstOrDefaultAsync();
        }

        public async Task<DssUploadDelivery[]> GetUploadsToProcessForOneYearAsync(string reportType)
        {
            var dateFrom = DateTime.UtcNow.AddMonths(-12);

            return await _dbSet
                .Include(x => x.ProvidingOrganization)
                .Where(x => x.DssUploadLines.Any(line => !line.IsProcessed) && x.UploadDeliveryType == reportType && x.UpdDtm >= dateFrom)
                .OrderBy(x => x.ProvidingOrganizationId)
                    .ThenBy(x => x.ReportPeriodYm)
                        .ThenBy(x => x.UpdDtm) //Users can upload the same listing multiple times. The processing of these listings follows a first-come, first-served approach.
                .ToArrayAsync();
        }

        public async Task<DssUploadLine?> GetUploadLineAsync(long uploadId, string orgCd, string sourceRecordNo)
        {
            var stopwatch = Stopwatch.StartNew();

            var line = await _dbContext.DssUploadLines.FirstOrDefaultAsync(x => 
                x.IncludingUploadDeliveryId ==  uploadId && 
                x.SourceOrganizationCd == orgCd && 
                x.SourceRecordNo == sourceRecordNo &&
                x.IsProcessed == false);

            stopwatch.Stop();

            _logger.LogDebug($"Fetched line ({orgCd} - {sourceRecordNo}) - {stopwatch.Elapsed.TotalMilliseconds} milliseconds");

            return line;
        }

        public async Task<List<UploadLineToProcess>> GetUploadLinesToProcessAsync(long uploadId)
        {
            return await _dbContext.DssUploadLines
                .Where(x => x.IncludingUploadDeliveryId == uploadId && x.IsProcessed == false)
                .Select(x => new UploadLineToProcess { SourceRecordNo = x.SourceRecordNo, OrgCd = x.SourceOrganizationCd })
                .ToListAsync();
        }

        public async Task<List<DssUploadLine>> GetUploadLineEntitiesToProcessAsync(long uploadId)
        {
            return await _dbContext.DssUploadLines
                .Where(x => x.IncludingUploadDeliveryId == uploadId && x.IsProcessed == false)
                .ToListAsync();
        }

        public async Task<DssUploadDelivery?> GetRentalListingUploadWithErrorsAsync(long uploadId, CancellationToken cancellationToken)
        {
            var query = _dbSet.AsNoTracking()
                .Where(x => x.UploadDeliveryId == uploadId && x.DssUploadLines.Any(x => x.IsSystemFailure || x.IsValidationFailure));
                
            if (_currentUser.OrganizationType != OrganizationTypes.BCGov)
            {
                query = query.Where(x => x.ProvidingOrganizationId == _currentUser.OrganizationId);
            }

            return await query.FirstOrDefaultAsync(cancellationToken);
        }

        public async Task<long[]> GetUploadLineIdsWithErrorsAsync(long uploadId, bool fullData, CancellationToken cancellationToken)
        {
            return await _dbContext.DssUploadLines
                .Where(x => x.IncludingUploadDeliveryId == uploadId && (fullData || x.IsValidationFailure || x.IsSystemFailure))
                .Select(x => x.UploadLineId)
                .ToArrayAsync(cancellationToken);
        }

        public async Task<UploadLineError> GetUploadLineWithErrorAsync(long lineId, CancellationToken cancellationToken)
        {
            return await _dbContext.DssUploadLines
                .Where(x => x.UploadLineId == lineId)
                .Select(x => new UploadLineError { LineText = x.SourceLineTxt, ErrorText = x.ErrorTxt, RegistrationTxt = x.RegistrationTxt })
                .FirstAsync(cancellationToken);
        }

        public async Task<bool> UploadHasErrors(long uploadId)
        {
            return await _dbContext.DssUploadLines
                .AnyAsync(x => x.IncludingUploadDeliveryId == uploadId && (x.IsValidationFailure || x.IsSystemFailure));
        }
        public async Task<int> GetTotalNumberOfUploadLines(long uploadId)
        {
            return await _dbContext.DssUploadLines.Where(x => x.IncludingUploadDeliveryId == uploadId).CountAsync();
        }

        public async Task<PagedDto<UploadHistoryViewDto>> GetUploadHistoryAsync(long? orgId, int pageSize, int pageNumber, string orderBy, string direction, string[] reportTypes, CancellationToken cancellationToken)
        {
            var query = _dbContext.DssRentalUploadHistoryViews.AsQueryable();

            if (reportTypes.Contains(UploadDeliveryTypes.LicenceData) && _currentUser.OrganizationType != OrganizationTypes.BCGov)
            {
                query = query.Where(x => x.ProvidingOrganizationId == _currentUser.OrganizationId);
            }
            else if (_currentUser.OrganizationType != OrganizationTypes.BCGov && _currentUser.OrganizationType != OrganizationTypes.LG)
            {
                query = query.Where(x => x.ProvidingOrganizationId == _currentUser.OrganizationId);
            }

            if (orgId != null)
            {
                query = query.Where(x => x.ProvidingOrganizationId == orgId);
            }

            if (reportTypes.Any())
            {
                query = query.Where(x => reportTypes.Contains(x.UploadDeliveryType));
                if (reportTypes.Contains(UploadDeliveryTypes.RegistrationData))
                {
                    query = query.Where(x => x.RegistrationStatus != "Not Applicable");
                }
            }

            var history = await PageAsync(query, pageSize, pageNumber, orderBy, direction, UploadHistoryViewDto.Projection, cancellationToken);

            return history;
        }

        public async Task<DssRentalUploadHistoryView?> GetRentalListingUpload(long deliveryId)
        {
            var stopwatch = Stopwatch.StartNew();

            var history = await _dbContext
                .DssRentalUploadHistoryViews
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.UploadDeliveryId == deliveryId);

            stopwatch.Stop();
            _logger.LogDebug($"GetRentalListingUpload = {stopwatch.Elapsed.TotalMilliseconds} milliseconds");

            return history;
        }

        public async Task<DssUploadDelivery?> GetUploadDeliveryAsync(long uploadId, CancellationToken cancellationToken)
        {
            var query = _dbSet.AsNoTracking()
                .Where(x => x.UploadDeliveryId == uploadId);

            if (_currentUser.OrganizationType != OrganizationTypes.BCGov)
            {
                query = query.Where(x => x.ProvidingOrganizationId == _currentUser.OrganizationId);
            }

            return await query.FirstOrDefaultAsync(cancellationToken);
        }
    }
}
