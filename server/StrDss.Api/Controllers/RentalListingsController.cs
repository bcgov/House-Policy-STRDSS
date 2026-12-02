using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using StrDss.Api.Authorization;
using StrDss.Api.Models;
using StrDss.Common;
using StrDss.Model;
using StrDss.Model.RentalReportDtos;
using StrDss.Service;

namespace StrDss.Api.Controllers
{
    [ApiVersion("1.0")]
    [Route("api/[controller]")]
    [ApiController]
    public class RentalListingsController : BaseApiController
    {
        private IRentalListingService _listingService;
        private IUploadDeliveryService _uploadService;

        public RentalListingsController(ICurrentUser currentUser, IConfiguration config, ILogger<StrDssLogger> logger,
            IRentalListingService listingService, IUploadDeliveryService uploadService) 
            : base(currentUser, config, logger)
        {
            _listingService = listingService;
            _uploadService = uploadService;
        }

        [ApiAuthorize(Permissions.ListingRead)]
        [HttpGet]
        public async Task<ActionResult> GetRentalListingsAsync(string? all, string? address, string? url, string? listingId, string? hostName, string? businessLicence, string? registrationNumber,
            bool? prRequirement, bool? blRequirement, long? lgId, bool recent = false,
            int pageSize = 10, int pageNumber = 1, string orderBy = "latestReportPeriodYm", string direction = "desc", bool includeTotalCount = true, CancellationToken cancellationToken = default)
        {
            var response = await _listingService.GetRentalListingsAsync(all, address, url, listingId, hostName, businessLicence, registrationNumber,
                prRequirement, blRequirement, lgId, recent,
                pageSize, pageNumber, orderBy, direction, includeTotalCount, cancellationToken);

            return Ok(response);
        }

        [ApiAuthorize(Permissions.ListingRead)]
        [HttpGet("count")]
        public async Task<ActionResult<int>> GetRentalListingsCountAsync(string? all, string? address, string? url, string? listingId, string? hostName, string? businessLicence, string? registrationNumber,
            bool? prRequirement, bool? blRequirement, long? lgId, bool recent = false, CancellationToken cancellationToken = default)
        {
            var count = await _listingService.GetRentalListingsCountAsync(all, address, url, listingId, hostName, businessLicence, registrationNumber,
                prRequirement, blRequirement, lgId, recent, cancellationToken);

            return Ok(count);
        }

        [ApiAuthorize(Permissions.ListingRead)]
        [HttpGet("grouped/count")]
        [Microsoft.AspNetCore.Http.EndpointSummary("Count of aggregated listing groups (same filters as grouped list).")]
        public async Task<ActionResult<int>> GetGroupedRentalListingsCountAsync(string? all, string? address, string? url, string? listingId, string? hostName, string? businessLicence, string? registrationNumber,
            bool? prRequirement, bool? blRequirement, long? lgId, bool recent = false, CancellationToken cancellationToken = default)
        {
            var count = await _listingService.GetGroupedRentalListingsCountAsync(all, address, url, listingId, hostName, businessLicence, registrationNumber,
                prRequirement, blRequirement, lgId, recent, cancellationToken);

            return Ok(count);
        }

        /// <summary>
        /// Child rows for one group. Registration: bcRegistryNo. No registration: matchAddressTxt, matchUnitNo, effectiveHostNm, and effectiveBusinessLicenceNo, including when every value is blank.
        /// </summary>
        [ApiAuthorize(Permissions.ListingRead)]
        [HttpGet("grouped/listings")]
        [Microsoft.AspNetCore.Http.EndpointSummary("Expand one aggregated group into listing rows (same global filters + recent as the grid).")]
        public async Task<ActionResult<List<RentalListingTableRowDto>>> GetGroupedListingChildrenAsync(string? all, string? address, string? url, string? listingId, string? hostName, string? businessLicence, string? registrationNumber,
            bool? prRequirement, bool? blRequirement, long? lgId, bool recent = false,
            string? bcRegistryNo = null, string? matchAddressTxt = null, string? matchUnitNo = null, string? effectiveHostNm = null, string? effectiveBusinessLicenceNo = null, CancellationToken cancellationToken = default)
        {
            var query = Request.Query;
            if (string.IsNullOrWhiteSpace(bcRegistryNo)
                && !(query.ContainsKey("matchAddressTxt")
                    && query.ContainsKey("matchUnitNo")
                    && query.ContainsKey("effectiveHostNm")
                    && query.ContainsKey("effectiveBusinessLicenceNo")))
            {
                return BadRequest(
                    "Provide bcRegistryNo for a registration group, or matchAddressTxt, matchUnitNo, effectiveHostNm, and effectiveBusinessLicenceNo for a no-registration group. Blank values select the null key.");
            }

            var rows = await _listingService.GetGroupedListingChildrenAsync(all, address, url, listingId, hostName, businessLicence, registrationNumber,
                prRequirement, blRequirement, lgId, recent, bcRegistryNo, matchAddressTxt, matchUnitNo, effectiveHostNm, effectiveBusinessLicenceNo, cancellationToken);

            return Ok(rows);
        }

        [ApiAuthorize(Permissions.ListingRead)]
        [HttpGet("grouped")]
        [Microsoft.AspNetCore.Http.EndpointSummary("Paged aggregated listing groups (parent grid only; expand loads child rows separately).")]
        public async Task<ActionResult<PagedDto<RentalListingGroupSummaryDto>>> GetGroupedRentalListingsAsync(string? all, string? address, string? url, string? listingId, string? hostName, string? businessLicence, string? registrationNumber,
            bool? prRequirement, bool? blRequirement, long? lgId, bool recent = false,
            int pageSize = 10, int pageNumber = 1, string orderBy = "latestReportPeriodYm", string direction = "desc", bool includeTotalCount = true, CancellationToken cancellationToken = default)
        {
            var page = await _listingService.GetGroupedRentalListingsPagedAsync(all, address, url, listingId, hostName, businessLicence, registrationNumber,
                prRequirement, blRequirement, lgId, recent, pageSize, pageNumber, orderBy, direction, includeTotalCount, cancellationToken);

            return Ok(page);
        }

        [ApiAuthorize(Permissions.ListingRead)]
        [HttpGet("host/count")]
        public async Task<ActionResult> CountHostListingsAsync(string hostName, CancellationToken cancellationToken)
        {
            var count = await _listingService.CountHostListingsAsync(hostName, cancellationToken);

            return Ok(count);
        }

        [ApiAuthorize(Permissions.ListingRead)]
        [HttpGet("{listingId}")]
        public async Task<ActionResult> GetRentalListingAsync(long listingId, CancellationToken cancellationToken)
        {
            var listing = await _listingService.GetRentalListingAsync(listingId, cancellationToken);

            if(listing == null)
            {
                return NotFound();
            }

            return Ok(listing);
        }

        [ApiAuthorize(Permissions.ListingRead)]
        [HttpGet("exports")]
        public async Task<ActionResult<List<RentalListingExtractDto>>> GetRetalListingExportsAsync(CancellationToken cancellationToken)
        {
            return Ok(await _listingService.GetRetalListingExportsAsync(cancellationToken));
        }


        [ApiAuthorize(Permissions.ListingRead)]
        [HttpGet("exports/{extractId}")]
        public async Task<ActionResult> GetRetalListingExportAsync(long extractId, CancellationToken cancellationToken)
        {
            var extract = await _listingService.GetRetalListingExportAsync(extractId, cancellationToken);

            if (extract == null)
            {
                return NotFound();
            }

            if (_currentUser.OrganizationType == OrganizationTypes.LG && extract.FilteringOrganizationId != _currentUser.OrganizationId)
            {
                return Unauthorized();
            }

            return File(extract.SourceBin!, "application/zip", $"STRlisting_{extract.RentalListingExtractNm}_{extract.UpdDtm.ToString("yyyyMMdd")}.zip");
        }

        /// <summary>
        /// Downloads a zipped CSV file containing all listings reported by platforms
        /// </summary>
        /// <returns>A zipped CSV file</returns>
        [ApiAuthorize(Permissions.RegistryView)]
        [ApiExplorerSettings(GroupName = Common.ApiTags.Aps)]
        [HttpGet("exports/fin")]
        public async Task<ActionResult> GetRetalListingExportFinAsync(CancellationToken cancellationToken)
        {
            var extract = await _listingService.GetRetalListingExportByNameAsync(ListingExportFileNames.Fin, cancellationToken);

            if (extract == null)
            {
                return NotFound();
            }

            return File(extract.SourceBin!, "application/zip", $"STRlisting_{extract.RentalListingExtractNm}_{extract.UpdDtm.ToString("yyyyMMdd")}.zip");
        }

        [ApiAuthorize(Permissions.AddressWrite)]
        [HttpPut("{rentalListingId}/address")]
        public async Task<ActionResult> UpdateAddressAsync(long rentalListingId, UpdateListingAddressDto dto, CancellationToken cancellationToken)
        {
            dto.RentalListingId = rentalListingId;

            var errors = await _listingService.UpdateAddressAsync(dto, cancellationToken);

            if (errors.Count > 0)
            {
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext);
            }

            return Ok();
        }

        [ApiAuthorize(Permissions.AddressWrite)]
        [HttpPut("{rentalListingId}/address/confirm")]
        public async Task<ActionResult> ConfirmAddressAsync(long rentalListingId, CancellationToken cancellationToken)
        {
            var errors = await _listingService.ConfirmAddressAsync(rentalListingId, cancellationToken);

            if (errors.Count > 0)
            {
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext);
            }

            return Ok();
        }

        [ApiAuthorize]
        [HttpGet("addresses/candidates")]
        public async Task<ActionResult<List<AddressDto>>> GetAddressCandidatesAsync(string addressString, CancellationToken cancellationToken)
        {   
            CommonUtils.SanitizeObject(addressString);
            var addresses = await _listingService.GetAddressCandidatesAsync(addressString, 3, cancellationToken);
            return Ok(addresses);
        }

        [ApiAuthorize(Permissions.TakdownFileUpload)]
        [HttpPost("takedownconfirmation")]
        public async Task<ActionResult> UploadTakedownConfrimationAsync([FromForm] PlatformDataUploadDto dto, CancellationToken cancellationToken)
        {
            Dictionary<string, List<string>> errors = new Dictionary<string, List<string>>();

            if (dto.File == null || dto.File.Length == 0)
            {
                errors.AddItem("File", $"File is null or empty.");
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext);
            }

            var maxSizeInMb = _config.GetValue<int>("RENTAL_LISTING_REPORT_MAX_SIZE");
            var maxSizeInB = (maxSizeInMb == 0 ? 2 : maxSizeInMb) * 1024 * 1024;

            if (dto.File.Length > maxSizeInB)
            {
                errors.AddItem("File", $"The file size exceeds the maximum size {maxSizeInMb}MB.");
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext);
            }

            if (!CommonUtils.IsTextFile(dto.File.ContentType))
            {
                errors.AddItem("File", $"Uploaded file is not a CSV file.");
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext);
            }

            using var stream = dto.File.OpenReadStream();

            errors = await _uploadService.UploadDataAsync(UploadDeliveryTypes.TakedownData, dto.ReportPeriod, dto.OrganizationId, stream, cancellationToken);

            if (errors.Count > 0)
            {
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext, "One or more validation errors occurred in uploaded file.");
            }

            return Ok();
        }

        [ApiAuthorize(Permissions.BlLinkWrite)]
        [HttpPut("{rentalListingId}/linkbl/{licenceId}")]
        public async Task<ActionResult> LinkBizLicenceAsync(long rentalListingId, long licenceId, CancellationToken cancellationToken)
        {
            var (errors, listing) = await _listingService.LinkBizLicenceAsync(rentalListingId, licenceId, cancellationToken);

            if (errors.Any())
            {
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext, "One or more validation errors occurred in uploaded file.");
            }

            return Ok(listing);
        }

        [ApiAuthorize(Permissions.BlLinkWrite)]
        [HttpPut("{rentalListingId}/unlinkbl")]
        public async Task<ActionResult> UnLinkBizLicenceAsync(long rentalListingId, CancellationToken cancellationToken)
        {
            var (errors, listing) = await _listingService.UnLinkBizLicenceAsync(rentalListingId, cancellationToken);

            if (errors.Any())
            {
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext, "One or more validation errors occurred in uploaded file.");
            }

            return Ok(listing);
        }

        /// <summary>
        /// Dismisses the "ID updated" banner by setting the listing status from U to A (Active).
        /// </summary>
        [ApiAuthorize(Permissions.ListingRead)]
        [HttpPut("{rentalListingId}/dismissidupdated")]
        public async Task<ActionResult> DismissIdUpdatedAsync(long rentalListingId, CancellationToken cancellationToken)
        {
            var updated = await _listingService.DismissIdUpdatedStatusAsync(rentalListingId, cancellationToken);
            if (!updated)
                return NotFound();
            return NoContent();
        }
    }
}
