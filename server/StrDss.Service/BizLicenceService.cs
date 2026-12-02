using CsvHelper;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using StrDss.Common;
using StrDss.Data;
using StrDss.Data.Entities;
using StrDss.Data.Repositories;
using StrDss.Model;
using StrDss.Service.CsvHelpers;
using System.Diagnostics;

namespace StrDss.Service
{
    public interface IBizLicenceService
    {
        Task<BizLicenceDto?> GetBizLicenceAsync(long businessLicenceId, CancellationToken cancellationToken);
        Task ProcessBizLicenceUploadMainAsync(DssUploadDelivery upload);
        Task<(long?, string?)> GetMatchingBusinessLicenceIdAndNoAsync(long orgId, string effectiveBizLicNo, CancellationToken cancellationToken);
        Task<List<BizLicenceSearchDto>> SearchBizLicenceAsync(long orgId, string bizLicNo, CancellationToken cancellationToken);

    }
    internal class BizLicenceService : ServiceBase, IBizLicenceService
    {
        private IBizLicenceRepository _bizLicenceRepo;
        private IUploadDeliveryRepository _uploadRepo;
        private IOrganizationRepository _orgRepo;
        private ICodeSetRepository _codeSetRepo;
        private IRentalListingRepository _listingRepo;
        private IRentalListingService _listingService;

        public BizLicenceService(ICurrentUser currentUser, IFieldValidatorService validator, IUnitOfWork unitOfWork, IHttpContextAccessor httpContextAccessor, ILogger<StrDssLogger> logger,
            IBizLicenceRepository bizLicenceRepo, IUploadDeliveryRepository uploadRepo, IOrganizationRepository orgRepo, ICodeSetRepository codeSetRepo, IRentalListingRepository listingRepo,
            IRentalListingService listingService) 
            : base(currentUser, validator, unitOfWork, httpContextAccessor, logger)
        {
            _bizLicenceRepo = bizLicenceRepo;
            _uploadRepo = uploadRepo;
            _orgRepo = orgRepo;
            _codeSetRepo = codeSetRepo;
            _listingRepo = listingRepo;
            _listingService = listingService;
        }

        public async Task<BizLicenceDto?> GetBizLicenceAsync(long businessLicenceId, CancellationToken cancellationToken)
        {
            return await _bizLicenceRepo.GetBizLicenceAsync(businessLicenceId, cancellationToken);
        }

        public async Task ProcessBizLicenceUploadMainAsync(DssUploadDelivery upload)
        {
            if (!_validator.CommonCodes.Any())
            {
                _validator.CommonCodes = await _codeSetRepo.LoadCodeSetAsync(CancellationToken.None);
            }

            var processStopwatch = Stopwatch.StartNew();

            _logger.LogInformation($"Processing Business Licence Upload Id ({upload.UploadDeliveryId}): {upload.ProvidingOrganization.OrganizationNm}");

            using var transaction = _unitOfWork.BeginTransaction();

            await _bizLicenceRepo.CreateBizLicTempTable();

            await ProcessBizLicenceUploadSubAsync(upload);

            _unitOfWork.SaveChanges();

            _logger.LogInformation($"Processed business licences and saved to a temporary table: {processStopwatch.Elapsed.TotalSeconds} seconds");

            var errorCount = upload.DssUploadLines.Count(x => x.IsValidationFailure);

            if (errorCount == 0) await _bizLicenceRepo.ProcessBizLicTempTable(upload.ProvidingOrganizationId);

            transaction.Commit();

            processStopwatch.Stop();

            var msg = errorCount == 0 ?
                $"Success: Finished Business Licence Upload Id ({upload.UploadDeliveryId}): {upload.ProvidingOrganization.OrganizationNm} - {processStopwatch.Elapsed.TotalSeconds} seconds" :
                $"Fail: Finished Business Licence Upload Id ({upload.UploadDeliveryId}): {upload.ProvidingOrganization.OrganizationNm} - {processStopwatch.Elapsed.TotalSeconds} seconds";

            _logger.LogInformation($"Finished: Business Licence Upload Id ({upload.UploadDeliveryId}): {upload.ProvidingOrganization.OrganizationNm} - {processStopwatch.Elapsed.TotalSeconds} seconds");
        }

        private async Task ProcessBizLicenceUploadSubAsync(DssUploadDelivery upload)
        {
            var processedCount = 0;
            var errorCount = 0;
            var header = upload.SourceHeaderTxt ?? "";

            var linesToProcess = await _uploadRepo.GetUploadLinesToProcessAsync(upload.UploadDeliveryId);
            var lineCount = linesToProcess.Count;

            foreach (var lineToProcess in linesToProcess)
            {
                var uploadLine = await _uploadRepo.GetUploadLineAsync(upload.UploadDeliveryId, lineToProcess.OrgCd, lineToProcess.SourceRecordNo);
                var csvOptions = CsvHelperUtils.GetOptions();

                var csv = header + Environment.NewLine + uploadLine!.SourceLineTxt;
                var textReader = new StringReader(csv);
                var csvReader = CsvReader.Create(textReader, csvOptions);

                var (orgCd, sourceRecordNo) = await ProcessLine(upload, header, uploadLine, csvReader);
                processedCount++;
                if (uploadLine.IsValidationFailure == true || uploadLine.IsSystemFailure == true) errorCount++;
             }

            upload.UploadStatus = errorCount > 0 ? UploadStatus.Failed : UploadStatus.Processed;
            upload.RegistrationStatus = UploadStatus.Processed;
            upload.UploadLinesTotal = lineCount;
            upload.UploadLinesProcessed = processedCount;
            upload.UploadLinesSuccess = processedCount - errorCount;
            upload.UploadLinesError = errorCount;
            upload.RegistrationLinesSuccess = 0;
            upload.RegistrationLinesError = 0;
            _unitOfWork.SaveChanges();
        }

        private async Task<(string orgCd, string sourceRecordNo)> ProcessLine(DssUploadDelivery upload, string header, DssUploadLine line, CsvReader csvReader)
        {
            var systemError = "";

            csvReader.Read();

            var row = csvReader.GetRecord<BizLicenceRowUntyped>();

            var org = await _orgRepo.GetOrganizationByOrgCdAsync(row.OrgCd);

            var errors = new Dictionary<string, List<string>>();

            _validator.Validate(Entities.BizLicenceRowUntyped, row, errors);

            if (errors.Count > 0)
            {
                SaveUploadLine(line, errors, true, "");
                return (row.OrgCd, row.BusinessLicenceNo);
            }

            row.LicenceStatusType = row.LicenceStatusType.IsEmpty() ? "ISSUED" : row.LicenceStatusType;

            try
            {
                await _bizLicenceRepo.InsertRowToBizLicTempTable(row, org.OrganizationId);
            }
            catch (Exception ex)
            {
                systemError = ex.Message;
            }

            SaveUploadLine(line, errors, false, systemError);

            return (row.OrgCd, row.BusinessLicenceNo);
        }

        private void SaveUploadLine(DssUploadLine uploadLine, Dictionary<string, List<string>> errors, bool isValidationFailure, string systemError)
        {
            uploadLine.IsValidationFailure = isValidationFailure;
            uploadLine.ErrorTxt = errors.ParseErrorWithUnderScoredKeyName();
            uploadLine.IsRegistrationFailure = false;

            uploadLine.IsSystemFailure = systemError.IsNotEmpty();
            if (uploadLine.IsSystemFailure)
            {
                uploadLine.ErrorTxt = systemError;
            }

            uploadLine.IsProcessed = true;
        }

        public async Task<(long?, string?)> GetMatchingBusinessLicenceIdAndNoAsync(long orgId, string effectiveBizLicNo, CancellationToken cancellationToken)
        {
            return await _bizLicenceRepo.GetMatchingBusinessLicenceIdAndNoAsync(orgId, effectiveBizLicNo, cancellationToken);
        }

        public async Task<List<BizLicenceSearchDto>> SearchBizLicenceAsync(long orgId, string bizLicNo, CancellationToken cancellationToken)
        {
            return await _bizLicenceRepo.SearchBizLicenceAsync(orgId, bizLicNo, cancellationToken);
        }
    }
}
