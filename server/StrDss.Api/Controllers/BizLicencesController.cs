using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using StrDss.Api.Authorization;
using StrDss.Api.Models;
using StrDss.Common;
using StrDss.Model;
using StrDss.Service;

namespace StrDss.Api.Controllers
{
    [ApiVersion("1.0")]
    [Route("api/[controller]")]
    [ApiController]
    public class BizLicencesController : BaseApiController
    {
        private IUploadDeliveryService _uploadService;
        private IBizLicenceService _bizLicenceService;

        public BizLicencesController(ICurrentUser currentUser, IConfiguration config, ILogger<StrDssLogger> logger,
            IUploadDeliveryService uploadService, IBizLicenceService bizLicenceService) 
            : base(currentUser, config, logger)
        {
            _uploadService = uploadService;
            _bizLicenceService = bizLicenceService;
        }

        [ApiAuthorize(Permissions.LicenceFileUpload)]
        [HttpPost]
        public async Task<ActionResult> UploadBizLicencesAsync([FromForm] PlatformDataUploadDto dto, CancellationToken cancellationToken)
        {
            Dictionary<string, List<string>> errors = new Dictionary<string, List<string>>();

            if (dto.File == null || dto.File.Length == 0)
            {
                errors.AddItem("File", $"File is null or empty.");
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext);
            }

            var maxSizeInMb = _config.GetValue<int>("BUISINESS_LICENCE_MAX_SIZE");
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

            errors = await _uploadService.UploadDataAsync(UploadDeliveryTypes.LicenceData, dto.ReportPeriod, dto.OrganizationId, stream, cancellationToken);

            if (errors.Count > 0)
            {
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext, "One or more validation errors occurred in uploaded file.");
            }

            return Ok();
        }

        [ApiAuthorize(Permissions.UploadHistoryRead)]
        [HttpGet("uploadhistory")]
        public async Task<ActionResult> GetUploadHistoryAsync(long? orgId, int pageSize, int pageNumber, string orderBy = "UpdDtm", string direction = "desc", CancellationToken cancellationToken = default)
        {
            if (_currentUser.OrganizationType != OrganizationTypes.BCGov)
            {
                orgId = _currentUser.OrganizationId;
            }

            var history = await _uploadService.GetUploadHistoryAsync(orgId, pageSize, pageNumber, orderBy, direction, new string[] { UploadDeliveryTypes.LicenceData }, cancellationToken);

            return Ok(history);
        }

        [ApiAuthorize(Permissions.ListingRead)]
        [HttpGet("{orgId}/{licenceNo}")]
        public async Task<ActionResult> SearchBizLicenceAsync(long orgId, string licenceNo, CancellationToken cancellationToken)
        {
            if (_currentUser.OrganizationType != OrganizationTypes.BCGov && _currentUser.OrganizationId != orgId)
            {
                var authError = new Dictionary<string, List<string>>();
                authError.AddItem("OrganizationId", $"The user is not authorized to read the licence data. The user's organization ({_currentUser.OrganizationId}) is not {orgId}.");
                return ValidationUtils.GetValidationErrorResult(authError, ControllerContext, "One or more validation errors occurred in uploaded file.");
            }

            var licenceNos = await _bizLicenceService.SearchBizLicenceAsync(orgId, licenceNo, cancellationToken);

            return Ok(licenceNos);
        }
    }
}
