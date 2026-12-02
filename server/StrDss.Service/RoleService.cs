using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using StrDss.Common;
using StrDss.Data;
using StrDss.Data.Entities;
using StrDss.Data.Repositories;
using StrDss.Model;
using StrDss.Model.UserDtos;

namespace StrDss.Service
{
    public interface IRoleService
    {
        Task<List<RoleDto>> GetRolesAsync(CancellationToken cancellationToken);
        Task<RoleDto?> GetRoleAsync(string roleCd, CancellationToken cancellationToken);
        Task<List<PermissionDto>> GetPermissionsAsync(CancellationToken cancellationToken);
        Task<Dictionary<string, List<string>>> CreateRoleAsync(RoleUpdateDto role, CancellationToken cancellationToken);
        Task<Dictionary<string, List<string>>> UpdateRoleAsync(RoleUpdateDto role, CancellationToken cancellationToken);
        Task<Dictionary<string, List<string>>> DeleteRoleAsync(string roleCd, CancellationToken cancellationToken);
    }
    internal class RoleService : ServiceBase, IRoleService
    {
        private IRoleRepository _roleRepo;

        public RoleService(ICurrentUser currentUser, IFieldValidatorService validator, IUnitOfWork unitOfWork, IHttpContextAccessor httpContextAccessor, ILogger<StrDssLogger> logger,
            IRoleRepository roleRepo) 
            : base(currentUser, validator, unitOfWork, httpContextAccessor, logger)
        {
            _roleRepo = roleRepo;
        }
        public async Task<List<RoleDto>> GetRolesAsync(CancellationToken cancellationToken)
        {
            return await _roleRepo.GetRolesAsync(cancellationToken);
        }

        public async Task<RoleDto?> GetRoleAsync(string roleCd, CancellationToken cancellationToken)
        {
            return await _roleRepo.GetRoleAsync(roleCd, cancellationToken);
        }
        public async Task<List<PermissionDto>> GetPermissionsAsync(CancellationToken cancellationToken)
        {
            return await _roleRepo.GetPermissionsAsync(cancellationToken);
        }
        public async Task<Dictionary<string, List<string>>> CreateRoleAsync(RoleUpdateDto role, CancellationToken cancellationToken)
        {
            var errors = new Dictionary<string, List<string>>();

            if (await _roleRepo.DoesRoleCdExistAsync(role.UserRoleCd, cancellationToken))
            {
                errors.AddItem("userRoleCd", $"Role Code [{role.UserRoleCd}] already exists.");
                return errors;
            }

            errors = await ValidateRoleDtoAsync(role, cancellationToken);

            if (errors.Count > 0)
            {
                return errors;
            }

            await _roleRepo.CreateRoleAsync(role, cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return errors;
        }

        private async Task<Dictionary<string, List<string>>> ValidateRoleDtoAsync(RoleUpdateDto role, CancellationToken cancellationToken)
        {
            var errors = new Dictionary<string, List<string>>();

            errors = _validator.Validate(Entities.Role, role, errors);

            var permissionCount = await _roleRepo.CountActivePermissionIdsAsync(role.Permissions, cancellationToken);
            if (permissionCount != role.Permissions.Count)
            {
                errors.AddItem("permission", $"Some of the permissions are invalid.");
            }

            if (await _roleRepo.DoesRoleWithSamePermissionsExistAsync(role.UserRoleCd, role.Permissions, cancellationToken))
            {
                errors.AddItem("permissions", $"A role with these permissions already exists. Duplicate roles are not permitted. Please modify the permissions and try again.");
            }

            return errors;
        }

        public async Task<Dictionary<string, List<string>>> UpdateRoleAsync(RoleUpdateDto role, CancellationToken cancellationToken)
        {
            var errors = new Dictionary<string, List<string>>();

            if (!await _roleRepo.DoesRoleCdExistAsync(role.UserRoleCd, cancellationToken))
            {
                errors.AddItem("userRoleCd", $"Role Code [{role.UserRoleCd}] not found.");
                return errors;
            }

            errors = await ValidateRoleDtoAsync(role, cancellationToken);

            if (errors.Count > 0)
            {
                return errors;
            }

            await _roleRepo.UpdateRoleAsync(role, cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return errors;
        }

        public async Task<Dictionary<string, List<string>>> DeleteRoleAsync(string roleCd, CancellationToken cancellationToken)
        {
            var errors = new Dictionary<string, List<string>>();

            var role = await _roleRepo.GetRoleAsync(roleCd, cancellationToken);

            if (role == null)
            {
                errors.AddItem("userRoleCd", $"Role Code [{roleCd}] not found.");
                return errors;
            }

            if (role.IsReferenced)
            {
                errors.AddItem("userRoleCd", $"Role Code [{roleCd}] is assigned to users and cannot be deleted.");
            }

            if (errors.Count > 0)
            {
                return errors;
            }

            await _roleRepo.DeleteRoleAsync(roleCd, cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return errors;
        }
    }
}
