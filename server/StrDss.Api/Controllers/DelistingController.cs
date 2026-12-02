using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using StrDss.Api.Authorization;
using StrDss.Api.Models;
using StrDss.Common;
using StrDss.Model;
using StrDss.Model.DelistingDtos;
using StrDss.Service;

namespace StrDss.Api.Controllers
{
    [ApiVersion("1.0")]
    [Route("api/[controller]")]
    [ApiController]
    public class DelistingController : BaseApiController
    {
        private IDelistingService _delistingService { get; }
        private IEmailMessageService _emailService;

        public DelistingController(ICurrentUser currentUser, IConfiguration config, ILogger<StrDssLogger> logger,
            IDelistingService delistingService, IEmailMessageService emailService)
            : base(currentUser, config, logger)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _delistingService = delistingService;
            _emailService = emailService;
        }

        [ApiAuthorize(Permissions.TakedownAction)]
        [HttpPost("warnings", Name = "CreateTakedownNotice")]
        public async Task<ActionResult> CreateTakedownNoticeAsync(TakedownNoticeCreateDto dto, CancellationToken cancellationToken)
        {
            var errors = await _delistingService.CreateTakedownNoticeAsync(dto, cancellationToken);
            if (errors.Count > 0)
            {
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext);
            }

            return NoContent();
        }

        [ApiAuthorize(Permissions.TakedownAction)]
        [HttpPost("warnings/preview", Name = "GetTakedownNoticePreview")]
        public async Task<ActionResult<EmailPreview>> GetTakedownNoticePreviewAsync(TakedownNoticeCreateDto dto, CancellationToken cancellationToken)
        {
            var (errors, preview) = await _delistingService.GetTakedownNoticePreviewAsync(dto, cancellationToken);
            if (errors.Count > 0)
            {
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext);
            }

            return preview;
        }

        [ApiAuthorize(Permissions.TakedownAction)]
        [HttpPost("bulkwarnings", Name = "CreateTakedownNoticesFromListing")]
        public async Task<ActionResult> CreateTakedownNoticesFromListingAsync(TakedownNoticesFromListingDto[] notices, CancellationToken cancellationToken)
        {
            var errors = await _delistingService.CreateTakedownNoticesFromListingAsync(notices, cancellationToken);

            if (errors.Count > 0)
            {
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext);
            }

            return NoContent();
        }

        [ApiAuthorize(Permissions.TakedownAction)]
        [HttpPost("bulkwarnings/preview", Name = "GetTakedownNoticesFromListingPreview")]
        public async Task<ActionResult> GetTakedownNoticesFromListingPreviewAsync(TakedownNoticesFromListingDto[] requests, CancellationToken cancellationToken)
        {
            var (errors, preview) = await _delistingService.GetTakedownNoticesFromListingPreviewAsync(requests, cancellationToken);

            if (errors.Count > 0)
            {
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext);
            }

            return Ok(preview);
        }

        [ApiAuthorize(Permissions.TakedownAction)]
        [HttpPost("requests", Name = "CreateTakedownRequest")]
        public async Task<ActionResult> CreateTakedownRequestAsync(TakedownRequestCreateDto dto, CancellationToken cancellationToken)
        {
            var errors = await _delistingService.CreateTakedownRequestAsync(dto, cancellationToken);
            if (errors.Count > 0)
            {
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext);
            }

            return NoContent();
        }

        [ApiAuthorize(Permissions.TakedownAction)]
        [HttpPost("requests/preview", Name = "GetTakedownRequestPreview")]
        public async Task<ActionResult<EmailPreview>> GetTakedownRequestPreviewAsync(TakedownRequestCreateDto dto, CancellationToken cancellationToken)
        {
            var (errors, preview) = await _delistingService.GetTakedownRequestPreviewAsync(dto, cancellationToken);
            if (errors.Count > 0)
            {
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext);
            }

            return preview;
        }

        [ApiAuthorize(Permissions.TakedownAction)]
        [HttpPost("bulkrequests", Name = "CreateTakedownRequestsFromListing")]
        public async Task<ActionResult> CreateTakedownRequestsFromListingAsync(TakedownRequestsFromListingDto[] requests, CancellationToken cancellationToken)
        {
            var errors = await _delistingService.CreateTakedownRequestsFromListingAsync(requests, cancellationToken);

            if (errors.Count > 0)
            {
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext);
            }

            return NoContent();
        }

        [ApiAuthorize(Permissions.TakedownAction)]
        [HttpPost("bulkrequests/preview", Name = "GetTakedownRequestsFromListingPreview")]
        public async Task<ActionResult> GetTakedownRequestsFromListingPreviewAsync(TakedownRequestsFromListingDto[] requests, CancellationToken cancellationToken)
        {
            var (errors, preview) = await _delistingService.GetTakedownRequestsFromListingPreviewAsync(requests, cancellationToken);

            if (errors.Count > 0)
            {
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext);
            }

            return Ok(preview);
        }

        [ApiAuthorize(Permissions.ProvinceAction)]
        [HttpPost("complianceorders/preview", Name = "GetComplianceOrdersFromListingPreview")]
        public async Task<ActionResult> GetComplianceOrdersFromListingPreviewAsync(ComplianceOrderDto[] requests, CancellationToken cancellationToken)
        {
            var (errors, preview) = await _delistingService.GetComplianceOrdersFromListingPreviewAsync(requests, cancellationToken);

            if (errors.Count > 0)
            {
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext);
            }

            return Ok(preview);
        }

        [ApiAuthorize(Permissions.ProvinceAction)]
        [HttpPost("complianceorders", Name = "CreateComplianceOrdersFromListing")]
        public async Task<ActionResult> CreateComplianceOrdersFromListingAsync(ComplianceOrderDto[] requests, CancellationToken cancellationToken)
        {
            var errors = await _delistingService.CreateComplianceOrdersFromListingAsync(requests, cancellationToken);

            if (errors.Count > 0)
            {
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext);
            }

            return NoContent();
        }
    }
}
