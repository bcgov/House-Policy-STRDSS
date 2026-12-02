using CsvHelper;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NetTopologySuite.Geometries;
using StrDss.Common;
using StrDss.Data;
using StrDss.Data.Entities;
using StrDss.Data.Repositories;
using StrDss.Model;
using StrDss.Model.OrganizationDtos;
using StrDss.Model.RentalReportDtos;
using Hangfire;
using StrDss.Service.CsvHelpers;
using StrDss.Service.EmailTemplates;
using StrDss.Service.Hangfire;
using StrDss.Service.HttpClients;
using System.Diagnostics;
using System.Text;

namespace StrDss.Service
{
    public interface IRentalListingReportService
    {
        Task ProcessRentalReportUploadAsync(DssUploadDelivery upload);
        Task CleaupAddressAsync();
    }
    internal class RentalListingReportService : ServiceBase, IRentalListingReportService
    {
        private readonly IOrganizationRepository _orgRepo;
        private readonly IUploadDeliveryRepository _uploadRepo;
        private readonly IRentalListingReportRepository _reportRepo;
        private readonly IPhysicalAddressRepository _addressRepo;
        private readonly IGeocoderService _geocoder;
        private readonly IUserRepository _userRepo;
        private readonly IEmailMessageService _emailService;
        private readonly IEmailMessageRepository _emailRepo;
        private readonly IBizLicenceRepository _bizLicRepo;
        private readonly IPermitValidationService _permitValidation;
        private readonly IConfiguration _config;
        private readonly IListingActionService _listingActionService;

        public RentalListingReportService(ICurrentUser currentUser, IFieldValidatorService validator, IUnitOfWork unitOfWork, IHttpContextAccessor httpContextAccessor,
            IOrganizationRepository orgRepo, IUploadDeliveryRepository uploadRepo, IRentalListingReportRepository reportRepo, IPhysicalAddressRepository addressRepo,
            IGeocoderService geocoder, IUserRepository userRepo, IEmailMessageService emailService, IEmailMessageRepository emailRepo, IBizLicenceRepository bizLicRepo,
            IPermitValidationService permitValidation, IConfiguration config, IListingActionService listingActionService, ILogger<StrDssLogger> logger)
            : base(currentUser, validator, unitOfWork, httpContextAccessor, logger)
        {
            ArgumentNullException.ThrowIfNull(currentUser);
            ArgumentNullException.ThrowIfNull(validator);
            ArgumentNullException.ThrowIfNull(unitOfWork);
            ArgumentNullException.ThrowIfNull(httpContextAccessor);
            ArgumentNullException.ThrowIfNull(logger);
            _orgRepo = orgRepo ?? throw new ArgumentNullException(nameof(orgRepo));
            _uploadRepo = uploadRepo ?? throw new ArgumentNullException(nameof(uploadRepo));
            _reportRepo = reportRepo ?? throw new ArgumentNullException(nameof(reportRepo));
            _addressRepo = addressRepo ?? throw new ArgumentNullException(nameof(addressRepo));
            _geocoder = geocoder ?? throw new ArgumentNullException(nameof(geocoder));
            _userRepo = userRepo ?? throw new ArgumentNullException(nameof(userRepo));
            _emailService = emailService ?? throw new ArgumentNullException(nameof(emailService));
            _emailRepo = emailRepo ?? throw new ArgumentNullException(nameof(emailRepo));
            _bizLicRepo = bizLicRepo ?? throw new ArgumentNullException(nameof(bizLicRepo));
            _permitValidation = permitValidation ?? throw new ArgumentNullException(nameof(permitValidation));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _listingActionService = listingActionService ?? throw new ArgumentNullException(nameof(listingActionService));
        }

        public async Task ProcessRentalReportUploadAsync(DssUploadDelivery upload)
        {
            var processStopwatch = Stopwatch.StartNew();

            _logger.LogInformation($"Processing Rental Listing Report {upload.ProvidingOrganizationId} - {upload.ReportPeriodYm} - {upload.ProvidingOrganization.OrganizationNm}");

            var reportPeriodYm = (DateOnly)upload.ReportPeriodYm!;
            var lineCount = await _uploadRepo.GetTotalNumberOfUploadLines(upload.UploadDeliveryId);
            var count = 0;

            var report = await _reportRepo.GetRentalListingReportAsync(upload.ProvidingOrganizationId, reportPeriodYm);

            if (report == null)
            {
                report = new DssRentalListingReport
                {
                    ReportPeriodYm = reportPeriodYm,
                    IsCurrent = false,
                    ProvidingOrganization = upload.ProvidingOrganization,
                };

                await _reportRepo.AddRentalListingReportAsync(report);

                _unitOfWork.SaveChanges();
            }

            var linesToProcess = await _uploadRepo.GetUploadLinesToProcessAsync(upload.UploadDeliveryId);

            var csvOptions = CsvHelperUtils.GetOptions();

            var memoryStream = new MemoryStream(upload.SourceBin!);
            using TextReader textReader = new StreamReader(memoryStream, Encoding.UTF8);

            using var csv = CsvReader.Create(textReader, csvOptions);

            var headerExists = csv.Headers.Count > 0;
            bool isSuccessful = false;
            bool isValid = false;
            bool isLastLine = false;
            int processedCount = 0;
            int errorCount = 0;
            int regErrorCount = 0;
            bool doValidateRegistration = await DoRegistrationValidation(upload.UploadUserGuid);

            while (csv.Read())
            {
                if (processedCount >= 500) break; //To process x lines per job

                count++;
                isLastLine = count == lineCount;

                var row = csv.GetRecord<RentalListingRowUntyped>(); //it has been parsed once, so no exception expected.

                var exists = linesToProcess.Any(x => x.OrgCd == row.OrgCd && x.SourceRecordNo == row.ListingId);

                if (!exists) continue;

                var uploadLine = await _uploadRepo.GetUploadLineAsync(upload.UploadDeliveryId, row.OrgCd, row.ListingId);

                if (uploadLine == null || uploadLine.IsProcessed)
                {
                    _logger.LogInformation($"Skipping listing - ({row.OrgCd} - {row.ListingId})");
                    continue;
                }

                _logger.LogInformation($"Processing listing ({row.OrgCd} - {row.ListingId})");

                var stopwatch = Stopwatch.StartNew();
                (isSuccessful, isValid) = await ProcessUploadLine(report, upload, uploadLine, row, doValidateRegistration, isLastLine);
                stopwatch.Stop();

                processedCount++;
                if (!isSuccessful) errorCount++;
                if (!isValid) regErrorCount++;

                _logger.LogInformation($"Finishing listing ({row.OrgCd} - {row.ListingId}): {stopwatch.Elapsed.TotalMilliseconds} milliseconds - {processedCount}/{lineCount}");
            }

            // Because we may be processing these uploads in blocks of 500, we need to do some running totals and update the upload record with the stats we need.
            var totalProcessed = upload.UploadLinesProcessed + processedCount;
            var totalRegErrors = doValidateRegistration ? upload.RegistrationLinesError + regErrorCount : 0;
            var totalErrors = upload.UploadLinesError + errorCount;

            // Update the delivery record with the stats we need.
            upload.UploadStatus = totalProcessed == lineCount ? UploadStatus.Processed : UploadStatus.Pending; // Current logic has only processed or pending for this upload
            upload.RegistrationStatus = totalProcessed == lineCount ? UploadStatus.Processed : UploadStatus.Pending;
            upload.UploadLinesTotal = lineCount;
            upload.UploadLinesProcessed = totalProcessed;
            upload.UploadLinesSuccess = totalProcessed - totalErrors;
            upload.UploadLinesError = totalErrors;
            upload.RegistrationLinesSuccess = doValidateRegistration ? 0 : totalProcessed - totalRegErrors;
            upload.RegistrationLinesError = totalRegErrors;
            _unitOfWork.SaveChanges();

            // A batch of 500 lines leaves the upload Pending and must not rebuild the listing summary.
            // Licence, registration, and takedown uploads do not call this method.
            EnqueueLatestReportRefreshWhenProcessed(upload.UploadStatus);

            if (!isLastLine)
            {
                processStopwatch.Stop();
                _logger.LogInformation($"Processed {processedCount} lines: {report.ReportPeriodYm.ToString("yyyy-MM")}, {report.ProvidingOrganization.OrganizationNm} - {processStopwatch.Elapsed.TotalSeconds} seconds");
                return;
            }

            await SendEmails(upload, doValidateRegistration, totalErrors);

            processStopwatch.Stop();
            _logger.LogInformation($"Finished: {report.ReportPeriodYm.ToString("yyyy-MM")}, {report.ProvidingOrganization.OrganizationNm} - {processStopwatch.Elapsed.TotalSeconds} seconds");
        }

        internal void EnqueueLatestReportRefreshWhenProcessed(string? uploadStatus)
        {
            if (uploadStatus != UploadStatus.Processed)
            {
                return;
            }

            BackgroundJob.Enqueue<HangfireJobs>(job => job.RefreshLatestRentalListingReportAsync());
        }

        private async Task<(bool, bool)> ProcessUploadLine(DssRentalListingReport report, DssUploadDelivery upload, DssUploadLine uploadLine, RentalListingRowUntyped row,
            bool doValidateRegistration, bool isLastLine)
        {
            var errors = new Dictionary<string, List<string>>();
            bool isRegistrationValid = false;
            string registrationTxt = RegistrationValidationText.DataInvalid;

            // Attempt to validate the registration number if it exists, and the user is allowed to do it this way
            if (doValidateRegistration)
            {
                // Use whichever registration number column is provided (reg_no or bc_reg_no)
                string registrationNo = !string.IsNullOrEmpty(row.RegNo) ? row.RegNo : row.BcRegNo;
                
                // either validate the registration number, or check if the property is straa exempt
                if (!string.IsNullOrEmpty(registrationNo)) 
                {
                    (isRegistrationValid, registrationTxt) = await _permitValidation.ValidateRegistrationPermitAsync(registrationNo, row.RentalUnit, row.RentalStreet, row.RentalPostal);
                }
                else if (!isRegistrationValid && string.IsNullOrEmpty(registrationNo) && !string.IsNullOrEmpty(row.RentalAddress))
                {
                    (isRegistrationValid, registrationTxt) = await _permitValidation.CheckStraaExemptionStatus(row.RentalAddress);
                }
            }
            else
            {
                isRegistrationValid = false;
                registrationTxt = RegistrationValidationText.ValidationNotExecuted;
            }

            if (!string.IsNullOrWhiteSpace(row.RptPeriod))
            {
                var normalized = DateUtils.NormalizeReportPeriod(row.RptPeriod);
                if (normalized != null)
                    row.RptPeriod = normalized;
            }
            // Validate of the incoming line
            _validator.Validate(Entities.RentalListingRowUntyped, row, errors);
            if (errors.Count > 0)
            {
                SaveUploadLine(uploadLine, errors, true, "", !isRegistrationValid, registrationTxt);
                if (isLastLine)  await _reportRepo.UpdateInactiveListings(upload.ProvidingOrganizationId);
                _unitOfWork.SaveChanges();
                return (false, isRegistrationValid);
            }


            var offeringOrg = await _orgRepo.GetOrganizationByOrgCdAsync(row.OrgCd); //already validated in the file upload
            using var tran = _unitOfWork.BeginTransaction();
            var listing = await CreateOrUpdateRentalListing(report, offeringOrg, row);
            AddContacts(listing, row);
            var (physicalAddress, systemError, lgTransferOccurred) = await CreateOrGetPhysicalAddress(listing, row, isRegistrationValid);
            listing.LocatingPhysicalAddress = physicalAddress;

            SaveUploadLine(uploadLine, errors, false, systemError, !isRegistrationValid, registrationTxt);

            _unitOfWork.SaveChanges();

            if (systemError.IsNotEmpty())
            {
                if (isLastLine)
                {
                    await _reportRepo.UpdateInactiveListings(upload.ProvidingOrganizationId);
                }

                tran.Commit();
                return (false, isRegistrationValid);
            }

            var (needUpdate, masterListing) = await CreateOrUpdateMasterListing(report.ReportPeriodYm, listing, offeringOrg, row, physicalAddress);

            if (lgTransferOccurred)
            {
                await _listingActionService.RecordActionAsync(new RecordListingActionDto
                {
                    RentalListingId = masterListing.RentalListingId,
                    ListingActionType = ListingActionTypes.LgTransfer
                }, CancellationToken.None);
            }

            if (needUpdate)
            {
                AddContacts(masterListing, row);
            }

            _unitOfWork.SaveChanges();

            await _reportRepo.UpdateListingStatus(upload.ProvidingOrganizationId, masterListing.RentalListingId);

            _unitOfWork.SaveChanges();

            if (isLastLine)
            {
                await _reportRepo.UpdateInactiveListings(upload.ProvidingOrganizationId);
            }

            tran.Commit();


            return (true, isRegistrationValid);
        }

        private void SaveUploadLine(DssUploadLine uploadLine, Dictionary<string, List<string>> errors, bool isValidationFailure, string systemError,
            bool isRegistrationFailure, string registrationTxt)
        {
            uploadLine.IsRegistrationFailure = isRegistrationFailure;
            uploadLine.RegistrationTxt = registrationTxt;
            uploadLine.IsValidationFailure = isValidationFailure;
            uploadLine.ErrorTxt = errors.ParseErrorWithUnderScoredKeyName();

            uploadLine.IsSystemFailure = systemError.IsNotEmpty();
            if (uploadLine.IsSystemFailure)
            {
                uploadLine.ErrorTxt = systemError;
            }

            uploadLine.IsProcessed = true;
        }

        private static void ApplyRowToListing(RentalListingRowUntyped row, DssRentalListing listing)
        {
            listing.PlatformListingNo = row.ListingId;
            listing.PlatformListingUrl = row.ListingUrl;
            listing.BusinessLicenceNo = row.BusLicNo;
            listing.BcRegistryNo = !string.IsNullOrEmpty(row.RegNo) ? row.RegNo : row.BcRegNo;
            listing.IsEntireUnit = row.IsEntireUnit == "Y";
            listing.AvailableBedroomsQty = CommonUtils.StringToShort(row.BedroomsQty);
            listing.NightsBookedQty = CommonUtils.StringToShort(row.NightsBookedQty);
            listing.SeparateReservationsQty = CommonUtils.StringToShort(row.ReservationsQty);
        }

        private async Task<DssRentalListing> CreateOrUpdateRentalListing(DssRentalListingReport report, OrganizationDto offeringOrg, RentalListingRowUntyped row)
        {
            var listing = await _reportRepo.GetRentalListingAsync(report.RentalListingReportId, offeringOrg.OrganizationId, row.ListingId);

            if (listing == null)
            {
                listing = new DssRentalListing();
                ApplyRowToListing(row, listing);
                await _reportRepo.AddRentalListingAsync(listing);
            }
            else
            {
                ApplyRowToListing(row, listing);
                _reportRepo.DeleteListingContacts(listing.RentalListingId);
            }

            listing.IncludingRentalListingReportId = report.RentalListingReportId;
            listing.OfferingOrganizationId = offeringOrg.OrganizationId;

            return listing;
        }

        private async Task<(DssPhysicalAddress, string, bool)> CreateOrGetPhysicalAddress(DssRentalListing listing, RentalListingRowUntyped row, bool isRegistrationValid)
        {
            var lgTransferOccurred = false;
            var address = row.RentalAddress;

            var physicalAddress = await _addressRepo.GetPhysicalAdderssFromMasterListingAsync(listing.OfferingOrganizationId, listing.PlatformListingNo, address);

            // brandnew address
            var error = "";
            if (physicalAddress == null)
            {
                var newAddress = new DssPhysicalAddress
                {
                    OriginalAddressTxt = row.RentalAddress
                };

                error = await _geocoder.GetAddressAsync(newAddress);

                if (error.IsEmpty() && newAddress.LocationGeometry is not null && newAddress.LocationGeometry is Point point)
                {
                    newAddress.ContainingOrganizationId = await _orgRepo.GetContainingOrganizationIdAsync(point);
                }

                await _addressRepo.AddPhysicalAddressAsync(newAddress);
                return (newAddress, error, lgTransferOccurred);
            }

            // same address as before
            if (physicalAddress!.OriginalAddressTxt.ToLower().Trim() == address.ToLower().Trim())
            {
                return (physicalAddress, "", lgTransferOccurred);
            }

            // different address after user edit or confirmation
            if ((physicalAddress.IsMatchCorrected != null && physicalAddress.IsMatchCorrected.Value) 
                || (physicalAddress.IsMatchVerified != null && physicalAddress.IsMatchVerified.Value))
            {
                //create a new physical address, link to the previous address, and flag is_changed_original_address
                var newAddress = _addressRepo.CopyAddress(physicalAddress);
                newAddress.OriginalAddressTxt = row.RentalAddress;
                newAddress.PhysicalAddressId = 0;

                newAddress.IsSystemProcessing = true;
                newAddress.IsChangedOriginalAddress = true;
                newAddress.ReplacingPhysicalAddressId = physicalAddress.PhysicalAddressId;

                listing.IsChangedOriginalAddress = true;

                if (isRegistrationValid)
                {
                    newAddress.RegRentalUnitNo = row.RentalUnit;
                    newAddress.RegRentalStreetNo = row.RentalStreet;
                    newAddress.RegRentalPostalCode = row.RentalPostal;
                }

                _addressRepo.ReplaceAddress(listing, newAddress);

                return (newAddress, error, lgTransferOccurred);
            }
            // different address without user edit or confirmation
            else
            {
                var newAddress = new DssPhysicalAddress
                {
                    OriginalAddressTxt = row.RentalAddress
                };

                if (isRegistrationValid)
                {
                    newAddress.RegRentalUnitNo = row.RentalUnit;
                    newAddress.RegRentalStreetNo = row.RentalStreet;
                    newAddress.RegRentalPostalCode = row.RentalPostal;
                }

                error = await _geocoder.GetAddressAsync(newAddress);

                if (error.IsEmpty() && newAddress.LocationGeometry is not null && newAddress.LocationGeometry is Point point)
                {
                    newAddress.ContainingOrganizationId = await _orgRepo.GetContainingOrganizationIdAsync(point);
                }

                newAddress.IsSystemProcessing = true;
                newAddress.IsChangedOriginalAddress = true;
                newAddress.ReplacingPhysicalAddressId = physicalAddress.PhysicalAddressId;

                listing.IsChangedOriginalAddress = true;

                if (physicalAddress.ContainingOrganizationId != newAddress.ContainingOrganizationId)
                {
                    listing.IsLgTransferred = true;
                    listing.LgTransferDtm = DateTime.UtcNow;
                    lgTransferOccurred = true;
                }                

                _addressRepo.ReplaceAddress(listing, newAddress);

                return (newAddress, error, lgTransferOccurred);
            }
        }

        private async Task<(bool needUpdate, DssRentalListing masterListing)> CreateOrUpdateMasterListing(DateOnly reportPeriodYm, DssRentalListing listing, OrganizationDto offeringOrg, RentalListingRowUntyped row, DssPhysicalAddress physicalAddress)
        {
            var masterListing = await _reportRepo.GetMasterListingAsync(offeringOrg.OrganizationId, listing.PlatformListingNo);            

            if (masterListing == null)
            {
                masterListing = new DssRentalListing();
                ApplyRowToListing(row, masterListing);
                await _reportRepo.AddRentalListingAsync(masterListing);
            }
            else
            {
                if (reportPeriodYm < masterListing!.DerivedFromRentalListing!.IncludingRentalListingReport!.ReportPeriodYm)
                    return (false, masterListing);

                ApplyRowToListing(row, masterListing);
                _reportRepo.DeleteListingContacts(masterListing.RentalListingId);
            }

            masterListing.IncludingRentalListingReportId = null;
            masterListing.OfferingOrganizationId = offeringOrg.OrganizationId;
            masterListing.DerivedFromRentalListingId = listing.RentalListingId;
            masterListing.LocatingPhysicalAddressId = physicalAddress.PhysicalAddressId;

            masterListing.EffectiveHostNm = CommonUtils.SanitizeAndUppercaseString(row.PropertyHostNm);

            var managingOrgId = physicalAddress.ContainingOrganizationId.HasValue ?
                await _orgRepo.GetManagingOrgIdAsync(physicalAddress.ContainingOrganizationId.Value, CancellationToken.None) : null;

            var needBusinessLicenceLink = await NeedBusinessLicenceLink(masterListing, managingOrgId);

            if (needBusinessLicenceLink)
            {
                if (!string.IsNullOrEmpty(masterListing.BusinessLicenceNo) && managingOrgId.HasValue)
                {
                    var sanitizedBizLicNo = CommonUtils.SanitizeAndUppercaseString(masterListing.BusinessLicenceNo);

                    var (businessLicenceId, businessLicenceNo) = await _bizLicRepo.GetMatchingBusinessLicenceIdAndNoAsync(
                        managingOrgId.Value,
                        sanitizedBizLicNo, CancellationToken.None
                    );

                    masterListing.GoverningBusinessLicenceId = businessLicenceId;
                    masterListing.EffectiveBusinessLicenceNo = businessLicenceNo ?? sanitizedBizLicNo;
                }
                else
                {
                    masterListing.GoverningBusinessLicenceId = null;
                    masterListing.EffectiveBusinessLicenceNo = string.Empty;
                }
            }

            (masterListing.NightsBookedQty, masterListing.SeparateReservationsQty) = 
                await _reportRepo.GetYtdValuesOfListingAsync(reportPeriodYm, offeringOrg.OrganizationId, masterListing.PlatformListingNo);

            //if these are changed, the master listing must be updated as well
            masterListing.IsLgTransferred = listing.IsLgTransferred != null ? listing.IsLgTransferred : masterListing.IsLgTransferred;
            masterListing.LgTransferDtm = listing.LgTransferDtm != null ? listing.LgTransferDtm : masterListing.LgTransferDtm;
            masterListing.IsChangedOriginalAddress = listing.IsChangedOriginalAddress != null ? listing.IsChangedOriginalAddress : masterListing.IsChangedOriginalAddress;

            return (true, masterListing);
        }

        private async Task<bool> NeedBusinessLicenceLink(DssRentalListing masterListing, long? managingOrgId)
        {
            // If there's no existing link, a link is needed
            if (masterListing.GoverningBusinessLicenceId == null)
                return true;

            // Get business licence number and organization ID from the repository
            var (blNo, orgId) = await _bizLicRepo.GetBizLicenceNoAndLgId(masterListing.GoverningBusinessLicenceId.Value);

            // A link is needed if the business licence number is null (not possible due to FK restriction)
            if (string.IsNullOrEmpty(blNo))
                return true;

            // A de-link is needed if the listing has no jurisdiction
            if (!managingOrgId.HasValue)
                return true;

            // A re-link is needed if the listing has been reassigned to a different jurisdiction
            if (managingOrgId.Value != orgId)
                return true;

            // Keep the overridden link if the business licence has been changed
            if (masterListing.IsChangedBusinessLicence == true)
                return false;

            // A re-link is needed if the platform BL has been changed.
            return CommonUtils.SanitizeAndUppercaseString(blNo) != CommonUtils.SanitizeAndUppercaseString(masterListing.BusinessLicenceNo ?? "");
        }

        private void AddContacts(DssRentalListing listing, RentalListingRowUntyped row)
        {
            AddContact(listing, "", row.PropertyHostNm, row.PropertyHostEmail, row.PropertyHostPhone, row.PropertyHostFax, row.PropertyHostAddress, 1, true);
            AddContact(listing, row.SupplierHost1Id, row.SupplierHost1Nm, row.SupplierHost1Email, row.SupplierHost1Phone, row.SupplierHost1Fax, row.SupplierHost1Address, 1, false);
            AddContact(listing, row.SupplierHost2Id, row.SupplierHost2Nm, row.SupplierHost2Email, row.SupplierHost2Phone, row.SupplierHost2Fax, row.SupplierHost2Address, 2, false);
            AddContact(listing, row.SupplierHost3Id, row.SupplierHost3Nm, row.SupplierHost3Email, row.SupplierHost3Phone, row.SupplierHost3Fax, row.SupplierHost3Address, 3, false);
            AddContact(listing, row.SupplierHost4Id, row.SupplierHost4Nm, row.SupplierHost4Email, row.SupplierHost4Phone, row.SupplierHost4Fax, row.SupplierHost4Address, 4, false);
            AddContact(listing, row.SupplierHost5Id, row.SupplierHost5Nm, row.SupplierHost5Email, row.SupplierHost5Phone, row.SupplierHost5Fax, row.SupplierHost5Address, 5, false);
        }

        private void AddContact(DssRentalListing listing, string hostNo, string name, string email, string phone, string fax, string address, short conatctNo, bool isOwner)
        {
            if (name.IsNotEmpty() || hostNo.IsNotEmpty() || email.IsNotEmpty() || phone.IsNotEmpty() || fax.IsNotEmpty() || address.IsNotEmpty())
            {
                listing.DssRentalListingContacts.Add(new DssRentalListingContact
                {
                    IsPropertyOwner = isOwner,
                    ListingContactNbr = conatctNo,
                    SupplierHostNo = hostNo,
                    FullNm = name,
                    PhoneNo = phone,
                    FaxNo = fax,
                    FullAddressTxt = address,
                    EmailAddressDsc = email,
                });
            }
        }

        public async Task CleaupAddressAsync()
        {
            var stopwatch = Stopwatch.StartNew();

            var addresses = await _addressRepo.GetPhysicalAddressesToCleanUpAsync();

            var totalCount = addresses.Count;
            var processedCount = 0;

            foreach (var address in addresses)
            {
                var stopwatchForGeocoder = Stopwatch.StartNew();

                var error = await _geocoder.GetAddressAsync(address);

                if (error.IsEmpty() && address.LocationGeometry is not null && address.LocationGeometry is Point point)
                {
                    address.ContainingOrganizationId = await _orgRepo.GetContainingOrganizationIdAsync(point);
                    address.IsSystemProcessing = true;
                }
                else
                {
                    address.IsSystemProcessing = false; //system error
                }

                processedCount++;

                stopwatchForGeocoder.Stop();

                var validationErrors = ValidateStringLengths(address);
                if (validationErrors.Any())
                {
                    _logger.LogWarning($"Address Cleanup: {address.OriginalAddressTxt} - Address validation errors: {string.Join(", ", validationErrors)}");

                    await _addressRepo.ReloadAddressAsync(address);
                    address.IsSystemProcessing = false;
                }

                _logger.LogInformation($"Address Cleanup (geocoder): {stopwatchForGeocoder.Elapsed.TotalMilliseconds} milliseconds - {processedCount}/{totalCount}");

                _unitOfWork.SaveChanges();
            }

            stopwatch.Stop();
            _logger.LogInformation($"Address Cleanup Finished: {stopwatch.Elapsed.TotalSeconds} seconds");
        }

        private static List<string> ValidateStringLengths(DssPhysicalAddress address)
        {
            var errors = new List<string>();
            var maxLengths = new Dictionary<string, int>
                {
                    { nameof(DssPhysicalAddress.OriginalAddressTxt), 250 },
                    { nameof(DssPhysicalAddress.MatchAddressTxt), 250 },
                    { nameof(DssPhysicalAddress.SiteNo), 50 },
                    { nameof(DssPhysicalAddress.BlockNo), 50 },
                    { nameof(DssPhysicalAddress.UnitNo), 100 },
                    { nameof(DssPhysicalAddress.CivicNo), 50 },
                    { nameof(DssPhysicalAddress.StreetNm), 50 },
                    { nameof(DssPhysicalAddress.StreetTypeDsc), 50 },
                    { nameof(DssPhysicalAddress.StreetDirectionDsc), 50 },
                    { nameof(DssPhysicalAddress.LocalityNm), 50 },
                    { nameof(DssPhysicalAddress.LocalityTypeDsc), 50 },
                    { nameof(DssPhysicalAddress.ProvinceCd), 5 }
                };

            foreach (var property in address.GetType().GetProperties())
            {
                if (property.PropertyType == typeof(string))
                {
                    var value = property.GetValue(address) as string;
                    if (value != null && maxLengths.ContainsKey(property.Name) && value.Length > maxLengths[property.Name])
                    {
                        errors.Add($"{property.Name} exceeds maximum length of {maxLengths[property.Name]} characters.");
                    }
                }
            }

            return errors;
        }

        private async Task<bool> DoRegistrationValidation(Guid? userGuid)
        {
            bool hasPermission = false;
            if (userGuid.HasValue)
            {
                (var user, List<string> permissions) = await _userRepo.GetUserAndPermissionsByGuidAsync(userGuid.Value);
                hasPermission = permissions.Any(p => p == Permissions.ValidateRegistration);
            }
            return hasPermission;
        }

        private async Task SendEmails(DssUploadDelivery upload, bool doValidateRegistration, int errorCount)
        {
            if (upload.UploadUserGuid == null) return;
            var user = await _userRepo.GetUserByGuidAsync((Guid)upload.UploadUserGuid!, CancellationToken.None);
            if (user == null) return;
            var history = await _uploadRepo.GetRentalListingUpload(upload.UploadDeliveryId);
            if (history == null) return;
            var adminEmail = _config.GetValue<string>("ADMIN_EMAIL");
            if (adminEmail == null) return;

            using var transaction = _unitOfWork.BeginTransaction();
            if (doValidateRegistration)
            {
                //upload.UploadDeliveryId
                var template = new RegistrationValidationComplete(_emailService)
                {
                    UserName = $"{user!.GivenNm}",
                    Link = "https://www2.gov.bc.ca/assets/gov/housing-and-tenancy/tools-for-government/short-term-rentals/quickstartguide_validation_for_minor_platforms_final.pdf",
                    DownloadLink = GetHostUrl() + "/registration-validation-history",
                    To = new string[] { user!.EmailAddressDsc! },
                    Info = $"{EmailMessageTypes.RegistrationValidation} for {user.FamilyNm}, {user.GivenNm}",
                    From = adminEmail
                };

                var emailEntity = new DssEmailMessage
                {
                    EmailMessageType = template.EmailMessageType,
                    MessageDeliveryDtm = DateTime.UtcNow,
                    MessageTemplateDsc = template.GetContent(),
                    IsHostContactedExternally = false,
                    IsSubmitterCcRequired = false,
                    LgPhoneNo = null,
                    UnreportedListingNo = null,
                    HostEmailAddressDsc = null,
                    LgEmailAddressDsc = null,
                    CcEmailAddressDsc = null,
                    UnreportedListingUrl = null,
                    LgStrBylawUrl = null,
                    InitiatingUserIdentityId = user.UserIdentityId,
                    AffectedByUserIdentityId = user.UserIdentityId,
                    InvolvedInOrganizationId = upload.ProvidingOrganizationId
                };

                await _emailRepo.AddEmailMessageAsync(emailEntity, CancellationToken.None);
                emailEntity.ExternalMessageNo = await template.SendEmailAsync(CancellationToken.None);
            }

            if (errorCount > 0)
            {
                //upload.UploadDeliveryId
                var template = new ListingUploadError(_emailService)
                {
                    UserName = $"{user!.GivenNm}",
                    NumErrors = (long)history.Errors!,
                    Link = GetHostUrl() + "/upload-listing-history",
                    To = new string[] { user!.EmailAddressDsc! },
                    Info = $"{EmailMessageTypes.ListingUploadError} for {user.FamilyNm}, {user.GivenNm}",
                    From = adminEmail
                };

                var emailEntity = new DssEmailMessage
                {
                    EmailMessageType = template.EmailMessageType,
                    MessageDeliveryDtm = DateTime.UtcNow,
                    MessageTemplateDsc = template.GetContent(),
                    IsHostContactedExternally = false,
                    IsSubmitterCcRequired = false,
                    LgPhoneNo = null,
                    UnreportedListingNo = null,
                    HostEmailAddressDsc = null,
                    LgEmailAddressDsc = null,
                    CcEmailAddressDsc = null,
                    UnreportedListingUrl = null,
                    LgStrBylawUrl = null,
                    InitiatingUserIdentityId = user.UserIdentityId,
                    AffectedByUserIdentityId = user.UserIdentityId,
                    InvolvedInOrganizationId = upload.ProvidingOrganizationId
                };

                await _emailRepo.AddEmailMessageAsync(emailEntity, CancellationToken.None);
                emailEntity.ExternalMessageNo = await template.SendEmailAsync(CancellationToken.None);
            }

            _unitOfWork.SaveChanges();
            transaction.Commit();
        }
    }
}
