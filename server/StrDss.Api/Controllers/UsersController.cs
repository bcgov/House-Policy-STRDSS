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
    public class UsersController : BaseApiController
    {
        private IUserService _userService;

        public UsersController(ICurrentUser currentUser, IConfiguration config, ILogger<StrDssLogger> logger,
            IUserService userService)
            : base(currentUser, config, logger)
        {
            _userService = userService;
        }

        [ApiAuthorize]
        [HttpGet("currentuser", Name = "GetCurrentUser")]
        public ActionResult<ICurrentUser> GetCurrentUser()
        {
            return Ok(_currentUser);
        }

        [ApiAuthorize(Permissions.UserRead)]
        [HttpGet("", Name = "GetUserList")]
        public async Task<ActionResult<PagedDto<UserListtDto>>> GetUserListAsync(string? status, string? search, long? organizationId, int pageSize, int pageNumber, string orderBy = "UpdDtm", string direction = "desc", CancellationToken cancellationToken = default)
        {
            var list = await _userService.GetUserListAsync(status ?? "", search ?? "", organizationId, pageSize, pageNumber, orderBy, direction, cancellationToken);
            return Ok(list);
        }

        [ApiAuthorize(Permissions.UserRead)]
        [HttpGet("{userId}", Name = "GetUser")]
        public async Task<ActionResult<UserDto>> GetUserAsync(long userId, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByIdAsync(userId, cancellationToken);

            if (user == null)
                return NotFound();

            return Ok(user);
        }

        [ApiAuthorize]
        [HttpPost("accessrequests", Name = "CreateAccessRequest")]
        public async Task<ActionResult> CreateAccessRequestAsync(AccessRequestCreateDto dto, CancellationToken cancellationToken)
        {
            var errors = await _userService.CreateAccessRequestAsync(dto, cancellationToken);

            if (errors.Count > 0)
            {
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext);
            }

            return Ok();
        }

        [ApiAuthorize(Permissions.UserWrite)]
        [HttpPut("accessrequests/deny", Name = "DenyRequest")]
        public async Task<ActionResult> DenyRequestAsync(AccessRequestDenyDto dto, CancellationToken cancellationToken)
        {
            var errors = await _userService.DenyAccessRequestAsync(dto, cancellationToken);

            if (errors.Count > 0)
            {
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext);
            }

            return Ok();
        }

        [ApiAuthorize(Permissions.UserWrite)]
        [HttpPut("accessrequests/approve", Name = "ApproveRequest")]
        public async Task<ActionResult> ApproveRequestAsync(AccessRequestApproveDto dto, CancellationToken cancellationToken)
        {
            var errors = await _userService.ApproveAccessRequestAsync(dto, cancellationToken);

            if (errors.Count > 0)
            {
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext);
            }

            return Ok();
        }

        [ApiAuthorize(Permissions.UserWrite)]
        [HttpPut("updateisenabled", Name = "UpdateIsEnabled")]
        public async Task<ActionResult> UpdateIsEnabledAsync(UpdateIsEnabledDto dto, CancellationToken cancellationToken)
        {
            var errors = await _userService.UpdateIsEnabledAsync(dto, cancellationToken);

            if (errors.Count > 0)
            {
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext);
            }

            return Ok();
        }

        [ApiAuthorize]
        [HttpGet("accessrequeststatuses", Name = "GetAccessRequestStatuses")]
        public async Task<ActionResult<List<DropdownStrDto>>> GetAccessRequestStatusesAsync(CancellationToken cancellationToken)
        {
            return Ok(await _userService.GetAccessRequestStatusesAsync(cancellationToken));
        }

        [ApiAuthorize]
        [HttpPut("accepttermsconditions", Name = "AcceptTermsConditions")]
        public async Task<ActionResult> AcceptTermsConditionsAsync(CancellationToken cancellationToken)
        {
            var errors = await _userService.AcceptTermsConditionsAsync(cancellationToken);

            if (errors.Count > 0)
            {
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext);
            }

            return Ok();
        }

        [ApiAuthorize(Permissions.UserWrite)]
        [HttpPut("{userId}", Name = "UpdateUser")]
        public async Task<ActionResult> UpdateUserAsync(long userId, UserUpdateDto dto, CancellationToken cancellationToken)
        {
            dto.UserIdentityId = userId;

            var errors = await _userService.UpdateUserAsync(dto, cancellationToken);

            if (errors.Count > 0)
            {
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext);
            }

            return Ok();
        }

        [ApiAuthorize]
        [HttpGet("currentuser/bceiduserinfo", Name = "GetBceidUserInfo")]
        public async Task<ActionResult> GetBceidUserInfoAsync(CancellationToken cancellationToken)
        {
            var userinfo = await _userService.GetBceidUserInfoAsync(cancellationToken);
            return Ok(userinfo);
        }

        [ApiAuthorize(Permissions.UserWrite)]
        [HttpPost("aps", Name = "CreateApsUser")]
        public async Task<ActionResult> CreateApsUserAsync(ApsUserCreateDto dto, CancellationToken cancellationToken)
        {
            var (errors, userId) = await _userService.CreateApsUserAsync(dto, cancellationToken);

            if (errors.Count > 0)
            {
                return ValidationUtils.GetValidationErrorResult(errors, ControllerContext);
            }

            return Ok(userId);
        }
    }
}
