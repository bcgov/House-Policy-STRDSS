using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StrDss.Common;
using StrDss.Data.Entities;
using StrDss.Model;
using StrDss.Model.UserDtos;
using System.Collections.Generic;
using System.Security;

namespace StrDss.Data.Repositories
{
    public interface IRoleRepository
    {
        Task<List<RoleDto>> GetRolesAsync(CancellationToken cancellationToken);
        Task<List<PermissionDto>> GetPermissionsAsync(CancellationToken cancellationToken);
        Task<RoleDto?> GetRoleAsync(string roleCd, CancellationToken cancellationToken);
        Task CreateRoleAsync(RoleUpdateDto role, CancellationToken cancellationToken);
        Task<int> CountActivePermissionIdsAsync(IEnumerable<string> permissions, CancellationToken cancellationToken);
        Task<bool> DoesRoleCdExistAsync(string roleCd, CancellationToken cancellationToken);
        Task<bool> DoesRoleWithSamePermissionsExistAsync(string roleCd, IEnumerable<string> permissions, CancellationToken cancellationToken);
        Task UpdateRoleAsync(RoleUpdateDto role, CancellationToken cancellationToken);
        Task DeleteRoleAsync(string roleCd, CancellationToken cancellationToken);
    }
    internal class RoleRepository : RepositoryBase<DssUserRole>, IRoleRepository
    {
        public RoleRepository(DssDbContext dbContext, ICurrentUser currentUser, ILogger<StrDssLogger> logger) 
            : base(dbContext, currentUser, logger)
        {
        }

        public async Task<List<RoleDto>> GetRolesAsync(CancellationToken cancellationToken)
        {
            return await _dbSet
                .Select(RoleDto.Projection)
                .ToListAsync(cancellationToken);
        }

        public async Task<RoleDto?> GetRoleAsync(string roleCd, CancellationToken cancellationToken)
        {
            return await _dbSet
                .Where(x => x.UserRoleCd == roleCd)
                .Select(RoleDto.Projection)
                .FirstOrDefaultAsync(cancellationToken);
        }

        public async Task<List<PermissionDto>> GetPermissionsAsync(CancellationToken cancellationToken)
        {
            return await _dbContext.DssUserPrivileges
                .Select(PermissionDto.Projection)
                .ToListAsync(cancellationToken);
        }

        public async Task<int> CountActivePermissionIdsAsync(IEnumerable<string> permissions, CancellationToken cancellationToken)
        {
            return await _dbContext.DssUserPrivileges.CountAsync(x => permissions.Contains(x.UserPrivilegeCd), cancellationToken);
        }

        public async Task CreateRoleAsync(RoleUpdateDto role, CancellationToken cancellationToken)
        {
            var roleEntity = role.ToSource();

            await _dbSet.AddAsync(roleEntity, cancellationToken);

            foreach (var permission in role.Permissions)
            {
                var rolePermission = new DssUserRolePrivilege
                {
                    UserPrivilegeCd = permission,
                    UserRoleCd = roleEntity.UserRoleCd,
                };

                roleEntity.DssUserRolePrivileges.Add(rolePermission);
            }
        }

        public async Task<bool> DoesRoleCdExistAsync(string roleCd, CancellationToken cancellationToken)
        {
            return await _dbSet.AnyAsync(x => x.UserRoleCd == roleCd, cancellationToken);
        }

        public async Task<bool> DoesRoleWithSamePermissionsExistAsync(string roleCd, IEnumerable<string> permissions, CancellationToken cancellationToken)
        {
            // Convert permissions to a sorted list to ensure order does not matter
            var sortedPermissions = permissions.Distinct().OrderBy(p => p).ToList();

            // Get roles and their permissions, excluding the specified roleCd
            var rolesWithPermissions = await _dbContext.DssUserRolePrivileges
                .Where(rp => rp.UserRoleCd != roleCd)
                .GroupBy(rp => rp.UserRoleCd)
                .Select(g => new
                {
                    UserRoleCd = g.Key,
                    Permissions = g.Select(rp => rp.UserPrivilegeCd).OrderBy(p => p).ToList()
                })
                .ToListAsync(cancellationToken);

            // Check if any role has the same permissions as provided
            return rolesWithPermissions.Any(rwp => rwp.Permissions.SequenceEqual(sortedPermissions));
        }


        public async Task UpdateRoleAsync(RoleUpdateDto role, CancellationToken cancellationToken)
        {
            var roleEntity = await _dbSet.Include(x => x.DssUserRolePrivileges).FirstAsync(x => x.UserRoleCd == role.UserRoleCd, cancellationToken);

            role.ApplyToSource(roleEntity);

            roleEntity.DssUserRolePrivileges.Clear();

            var permissions = role.Permissions.Distinct();
            
            foreach (var permission in role.Permissions)
            {
                var rolePermission = new DssUserRolePrivilege
                {
                    UserPrivilegeCd = permission,
                    UserRoleCd = roleEntity.UserRoleCd,
                };

                roleEntity.DssUserRolePrivileges.Add(rolePermission);
            }
        }

        public async Task DeleteRoleAsync(string roleCd, CancellationToken cancellationToken)
        {
            var roleEntity = await _dbSet
                .Include(x => x.DssUserRolePrivileges)
                .FirstAsync(x => x.UserRoleCd == roleCd, cancellationToken);

            roleEntity.DssUserRolePrivileges.Clear();

            _dbSet.Remove(roleEntity);
        }
    }
}
