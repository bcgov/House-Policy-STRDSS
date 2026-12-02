using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using StrDss.Api.Authorization;
using StrDss.Common;
using StrDss.Model;
using StrDss.Model.OrganizationDtos;
using StrDss.Service;

namespace StrDss.Api.Controllers
{
    [ApiVersion("1.0")]
    [Route("api/[controller]")]
    [ApiController]
    public class OrganizationsController : BaseApiController
    {
        private IOrganizationService _orgService;

        public OrganizationsController(ICurrentUser currentUser, IConfiguration config, ILogger<StrDssLogger> logger,
            IOrganizationService orgService) 
            : base(currentUser, config, logger)
        {
            _orgService = orgService;
        }
        [ApiAuthorize]
        [HttpGet("localgovtypes", Name = "GetLocalGovTypes")]
        public async Task<ActionResult<List<LocalGovTypeDto>>> GetLocalGovTypesAsync(CancellationToken cancellationToken)
        {
            return Ok(await _orgService.GetLocalGovTypesAsync(cancellationToken));
        }

        [ApiAuthorize]
        [HttpGet("economicregions", Name = "GetEconomicRegions")]
        public async Task<ActionResult<List<EconomicRegionDto>>> GetEconomicRegionsAsync(CancellationToken cancellationToken)
        {
            return Ok(await _orgService.GetEconomicRegionsAsync(cancellationToken));
        }

        [ApiAuthorize]
        [HttpGet("types", Name = "GetOrganizationTypes")]
        public async Task<ActionResult<List<OrganizationTypeDto>>> GetOrganizationTypesAsync(CancellationToken cancellationToken)
        {
            return Ok(await _orgService.GetOrganizationTypesAsync(cancellationToken));
        }

        [ApiAuthorize]
        [HttpGet("", Name = "GetOrganizations")]
        public async Task<ActionResult<List<OrganizationDto>>> GetOrganizationsAsync(string? type, CancellationToken cancellationToken)
        {
            return Ok(await _orgService.GetOrganizationsAsync(type, cancellationToken));
        }

        [ApiAuthorize]
        [HttpGet("dropdown", Name = "GetOrganizationsDropdown")]
        public async Task<ActionResult<List<DropdownNumDto>>> GetOrganizationsDropdownAsync(string? type, CancellationToken cancellationToken)
        {
            return Ok(await _orgService.GetOrganizationsDropdownAsync(type, cancellationToken));
        }

        /// <summary>
        /// Retrieves the Short-Term Rental (STR) requirements for a specified location based on longitude and latitude coordinates.
        /// Validates the geographical boundaries of the input values to ensure they fall within acceptable ranges.
        /// </summary>
        /// <param name="longitude">The longitude of the location, must be between -180 and 180 degrees.</param>
        /// <param name="latitude">The latitude of the location, must be between -90 and 90 degrees.</param>
        /// <param name="cancellationToken">Token that is signalled when the client aborts the request.</param>
        /// <returns>An object containing STR requirements for the given location, or a validation error if the input is invalid.</returns>
        [ApiAuthorize(Permissions.RegistryView)]
        [ApiExplorerSettings(GroupName = Common.ApiTags.Aps)]
        [HttpGet("strrequirements", Name = "GetStrRequirements")]
        public async Task<ActionResult<StrRequirementsDto>> GetStrRequirementsAsync(double longitude, double latitude, CancellationToken cancellationToken)
        {
            var errors = new Dictionary<string, List<string>>();

            if (longitude < -180 || longitude > 180)
                errors.AddItem("logitude", "Longitude must be between -180 and 180 degrees.");

            if (latitude < -90 || latitude > 90)
                errors.AddItem("latitude", "Longitude must be between -180 and 180 degrees.");

            if (errors.Any())
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext, "One or more validation errors occurred.");

            var strRequirement = await _orgService.GetStrRequirementsAsync(longitude, latitude, cancellationToken);

            if (strRequirement == null)
            {
                return NotFound();
            }

            return Ok(await _orgService.GetStrRequirementsAsync(longitude, latitude, cancellationToken));
        }


        [ApiAuthorize(Permissions.PlatformRead)]
        [HttpGet("platforms")]
        public async Task<ActionResult<List<PlatformViewDto>>> GetPlatformsAsync(int pageSize = 10, int pageNumber = 1, string orderBy = "OrganizationNm", string direction = "asc", CancellationToken cancellationToken = default)
        {
            var platforms = await _orgService.GetPlatformsAsync(pageSize, pageNumber, orderBy, direction, cancellationToken);
            return Ok(platforms);
        }

        [ApiAuthorize(Permissions.PlatformRead)]
        [HttpGet("platforms/{id}")]
        public async Task<ActionResult<PlatformViewDto>> GetPlatformAsync(long id, CancellationToken cancellationToken)
        {
            var platform = await _orgService.GetPlatformAsync(id, cancellationToken);

            if (platform == null)
            {
                return NotFound();
            }

            return Ok(platform);
        }

        [ApiAuthorize] 
        [HttpGet("platformTypeDropdown", Name = "GetPlatformTypesDropdown")]
        public async Task<ActionResult<List<PlatformTypeDto>>> GetPlatformTypesDropDownAsync(CancellationToken cancellationToken)
        {
            var platformTypes = await _orgService.GetPlatformTypesAsync(cancellationToken);

            return Ok(platformTypes);
        }

        [ApiAuthorize(Permissions.PlatformWrite)] 
        [HttpPost("platforms", Name = "CreatePlatform")]
        public async Task<ActionResult> CreatePlatformAsync(PlatformCreateDto dto, CancellationToken cancellationToken)
        {
            var (errors, id) = await _orgService.CreatePlatformAsync(dto, cancellationToken);

            if (errors.Any())
            {
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext);
            }

            return Ok(id);
        }

        [ApiAuthorize(Permissions.PlatformWrite)]
        [HttpPut("platforms/{id}", Name = "UpdatePlatform")]
        public async Task<ActionResult> UpdatePlatformAsync(PlatformUpdateDto dto, long id, CancellationToken cancellationToken)
        {
            dto.OrganizationId = id;

            var errors = await _orgService.UpdatePlatformAsync(dto, cancellationToken);

            if (errors.Any())
            {
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext);
            }

            return Ok();
        }

        [ApiAuthorize(Permissions.PlatformWrite)]
        [HttpPost("platforms/subsidiaries", Name = "CreatePlatformSub")]
        public async Task<ActionResult> CreatePlatformSubAsync(PlatformSubCreateDto dto, CancellationToken cancellationToken)
        {
            var (errors, id) = await _orgService.CreatePlatformSubAsync(dto, cancellationToken);

            if (errors.Any())
            {
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext);
            }

            return Ok(id);
        }

        [ApiAuthorize(Permissions.PlatformWrite)]
        [HttpPut("platforms/subsidiaries/{id}", Name = "UpdatePlatformSub")]
        public async Task<ActionResult> UpdatePlatformSubAsync(PlatformSubUpdateDto dto, long id, CancellationToken cancellationToken)
        {
            dto.OrganizationId = id;

            var errors = await _orgService.UpdatePlatformSubAsync(dto, cancellationToken);

            if (errors.Any())
            {
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext);
            }

            return Ok();
        }

        [ApiAuthorize(Permissions.JurisdictionRead)]
        [HttpGet("localgovs")]
        public async Task<ActionResult<List<LocalGovViewDto>>> GetLocalGovsAsync(int pageSize = 10, int pageNumber = 1, string orderBy = "OrganizationNm", string direction = "asc", CancellationToken cancellationToken = default)
        {
            var lgs = await _orgService.GetLocalGovsAsync(pageSize, pageNumber, orderBy, direction, cancellationToken);
            return Ok(lgs);
        }

        [ApiAuthorize(Permissions.JurisdictionRead)]
        [HttpGet("localgovs/{id}")]
        public async Task<ActionResult<LocalGovViewDto>> GetLocalGovAsync(long id, CancellationToken cancellationToken)
        {
            var lg = await _orgService.GetLocalGovAsync(id, cancellationToken);

            if (lg == null)
            {
                return NotFound();
            }

            return Ok(lg);
        }

        [ApiAuthorize(Permissions.JurisdictionWrite)]
        [HttpPut("localgovs/{id}", Name = "UpdateLocalGov")]
        public async Task<ActionResult> UpdateLocalGovAsync(LocalGovUpdateDto dto, long id, CancellationToken cancellationToken)
        {
            dto.OrganizationId = id;

            var errors = await _orgService.UpdateLocalGovAsync(dto, cancellationToken);

            if (errors.Any())
            {
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext);
            }

            return Ok();
        }

        [ApiAuthorize(Permissions.JurisdictionRead)]
        [HttpGet("localgovs/jurisdictions/{id}")]
        public async Task<ActionResult<JurisdictionsViewDto>> GetJurisdictionAsync(long id, CancellationToken cancellationToken)
        {
            var jurisdiction = await _orgService.GetJurisdictionAsync(id, cancellationToken);

            if (jurisdiction == null)
            {
                return NotFound();
            }

            return Ok(jurisdiction);
        }

        [ApiAuthorize(Permissions.JurisdictionWrite)]
        [HttpPut("localgovs/jurisdictions/{id}", Name = "UpdateJurisdiction")]
        public async Task<ActionResult> UpdateJurisdictionAsync(JurisdictionUpdateDto dto, long id, CancellationToken cancellationToken)
        {
            dto.OrganizationId = id;

            var errors = await _orgService.UpdateJurisdictionAsync(dto, cancellationToken);

            if (errors.Any())
            {
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext);
            }

            return Ok();
        }
    }
}
