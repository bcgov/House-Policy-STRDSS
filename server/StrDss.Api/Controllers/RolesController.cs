using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using StrDss.Api.Authorization;
using StrDss.Common;
using StrDss.Model;
using StrDss.Model.UserDtos;
using StrDss.Service;

namespace StrDss.Api.Controllers
{
    [ApiVersion("1.0")]
    [Route("api/[controller]")]
    [ApiController]
    public class RolesController : BaseApiController
    {
        private IRoleService _roleService;

        public RolesController(ICurrentUser currentUser, IConfiguration config, ILogger<StrDssLogger> logger,
            IRoleService roleService) 
            : base(currentUser, config, logger)
        {
            _roleService = roleService;
        }

        [ApiAuthorize(Permissions.RoleRead)]
        [HttpGet("", Name = "GetRoles")]
        public async Task<ActionResult<List<RoleDto>>> GetRolesAsync(CancellationToken cancellationToken)
        {
            return Ok(await _roleService.GetRolesAsync(cancellationToken));
        }

        [ApiAuthorize(Permissions.RoleRead)]
        [HttpGet("{roleCd}", Name = "GetRole")]
        public async Task<ActionResult<RoleDto>> GetRoleAsync(string roleCd, CancellationToken cancellationToken)
        {
            return Ok(await _roleService.GetRoleAsync(roleCd, cancellationToken));
        }

        [ApiAuthorize(Permissions.RoleRead)]
        [HttpGet("permissions", Name = "GetPermissions")]
        public async Task<ActionResult<List<PermissionDto>>> GetPermissionsAsync(CancellationToken cancellationToken)
        {
            return Ok(await _roleService.GetPermissionsAsync(cancellationToken));
        }

        [ApiAuthorize(Permissions.RoleWrite)]
        [HttpPost("", Name = "CreateRole")]
        public async Task<ActionResult> CreateRoleAsync(RoleUpdateDto dto, CancellationToken cancellationToken)
        {
            var errors = await _roleService.CreateRoleAsync(dto, cancellationToken);

            if (errors.Count > 0)
            {
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext);
            }

            return NoContent();
        }

        [ApiAuthorize(Permissions.RoleWrite)]
        [HttpPut("{roleCd}", Name = "UpdateRole")]
        public async Task<ActionResult> UpdateRoleAsync(string roleCd, RoleUpdateDto dto, CancellationToken cancellationToken)
        {
            dto.UserRoleCd = roleCd;

            var errors = await _roleService.UpdateRoleAsync(dto, cancellationToken);

            if (errors.Count > 0)
            {
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext);
            }

            return NoContent();
        }

        [ApiAuthorize(Permissions.RoleWrite)]
        [HttpDelete("{roleCd}", Name = "DeleteRole")]
        public async Task<ActionResult> DeleteRoleAsync(string roleCd, CancellationToken cancellationToken)
        {
            var errors = await _roleService.DeleteRoleAsync(roleCd, cancellationToken);

            if (errors.Count > 0)
            {
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext);
            }

            return NoContent();
        }

    }
}
