using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StrDss.Common;
using StrDss.Data.Entities;
using StrDss.Model;
using StrDss.Model.UserDtos;

namespace StrDss.Data.Repositories
{
    public interface IUserRepository
    {
        Task<PagedDto<UserListtDto>> GetUserListAsync(string status, string search, long? orgranizationId, int pageSize, int pageNumber, string orderBy, string direction, CancellationToken cancellationToken);
        Task CreateUserAsync(UserCreateDto dto, CancellationToken cancellationToken);
        Task<(UserDto? user, List<string> permissions)> GetUserAndPermissionsByGuidAsync(Guid guid);
        Task<(UserDto? user, List<string> permissions)> GetUserAndPermissionsByCurrentUserAsync();
        Task<(UserDto? user, List<string> permissions)> GetUserAndPermissionsByDisplayNameAsync(string displayName);
        Task<UserDto?> GetUserByIdAsync(long id, CancellationToken cancellationToken);
        Task<UserDto?> GetUserByGuidAsync(Guid guid, CancellationToken cancellationToken);
        Task<UserDto?> GetUserByCurrentUserAsync(CancellationToken cancellationToken);
        Task UpdateUserAsync(UserDto dto, CancellationToken cancellationToken);
        Task UpdateUserAsync(UserUpdateDto dto, CancellationToken cancellationToken);
        Task DenyAccessRequestAsync(AccessRequestDenyDto dto, CancellationToken cancellationToken);
        Task ApproveAccessRequestAsync(AccessRequestApproveDto dto, string role, CancellationToken cancellationToken);
        Task<List<UserDto>> GetAdminUsersAsync(CancellationToken cancellationToken);
        Task UpdateIsEnabledAsync(UpdateIsEnabledDto dto, CancellationToken cancellationToken);
        Task<List<DropdownStrDto>> GetAccessRequestStatusesAsync(CancellationToken cancellationToken);
        Task AcceptTermsConditionsAsync(CancellationToken cancellationToken);
        Task UpdateUserNamesAsync(long userId, string firstName, string lastName);
        Task<DssUserIdentity> CreateApsUserAsync(ApsUserCreateDto dto, CancellationToken cancellationToken);
        Task<bool> ApsUserExistsAsync(string clientId, CancellationToken cancellationToken);
    }
    internal class UserRepository : RepositoryBase<DssUserIdentity>, IUserRepository
    {
        public UserRepository(DssDbContext dbContext, ICurrentUser currentUser, ILogger<StrDssLogger> logger) 
            : base(dbContext, currentUser, logger)
        {
        }

        public async Task<PagedDto<UserListtDto>> GetUserListAsync(string status, string search, long? orgranizationId, int pageSize, int pageNumber, string orderBy, string direction, CancellationToken cancellationToken)
        {
            var query = _dbContext.DssUserIdentityViews.AsQueryable();

            if (status.IsNotEmpty() && status != "All")
            {
                query = query.Where(x => x.AccessRequestStatusCd == status);
            }

            if (orgranizationId != null)
            {
                query = query.Where(x => x.RepresentedByOrganizationId == orgranizationId);
            }

            if (search.IsNotEmpty())
            {
                query = query.Where(x => x.GivenNm != null && x.GivenNm.Contains(search)
                    || x.FamilyNm != null && x.FamilyNm.Contains(search)
                    || x.OrganizationNm != null && x.OrganizationNm.Contains(search)
                    || x.OrganizationType != null && x.OrganizationType.Contains(search)
                    || x.EmailAddressDsc != null && x.EmailAddressDsc.Contains(search)
                );
            }

            var results = await PageAsync(query, pageSize, pageNumber, orderBy, direction, UserListtDto.Projection, cancellationToken);

            return results;
        }

        public async Task CreateUserAsync(UserCreateDto dto, CancellationToken cancellationToken)
        {
            await _dbContext.AddAsync(dto.ToSource(), cancellationToken);
        }

        public async Task<(UserDto? user, List<string> permissions)> GetUserAndPermissionsByGuidAsync(Guid guid)
        {
            var user = await _dbSet
                .Where(x => x.UserGuid == guid)
                .Select(UserDto.Projection)
                .FirstOrDefaultAsync();

            if (user == null)
                return (null, new List<string>());

            var permissions = await _dbContext.DssUserRoleAssignments
                .Where(x => x.UserIdentity.UserGuid == guid)
                .SelectMany(x => x.UserRoleCdNavigation.DssUserRolePrivileges)
                .Select(x => x.UserPrivilegeCd)
                .Distinct()
                .ToListAsync();

            return (user, permissions);
        }

        public async Task<(UserDto? user, List<string> permissions)> GetUserAndPermissionsByCurrentUserAsync()
        {
            var query = _dbSet.AsQueryable();

            if (_currentUser.IsBcServicesCard)
            {
                query = query.Where(x => x.ExternalIdentityCd == _currentUser.ExternalIdentityCd);
            }
            else
            {
                query = query.Where(x => x.UserGuid == _currentUser.UserGuid);
            }

            var user = await query.Select(UserDto.Projection).FirstOrDefaultAsync();

            if (user == null)
                return (null, new List<string>());

            var permissions = await _dbContext.DssUserRoleAssignments
                .Where(x => x.UserIdentityId == user.UserIdentityId)
                .SelectMany(x => x.UserRoleCdNavigation.DssUserRolePrivileges)
                .Select(x => x.UserPrivilegeCd)
                .Distinct()
                .ToListAsync();

            return (user, permissions);
        }

        public async Task<(UserDto? user, List<string> permissions)> GetUserAndPermissionsByDisplayNameAsync(string displayName)
        {
            var user = await _dbSet
                .Where(x => x.DisplayNm == displayName)
                .Select(UserDto.Projection)
                .FirstOrDefaultAsync();

            if (user == null)
                return (null, new List<string>());

            var permissions = await _dbContext.DssUserRoleAssignments
                .Where(x => x.UserIdentityId == user.UserIdentityId)
                .SelectMany(x => x.UserRoleCdNavigation.DssUserRolePrivileges)
                .Select(x => x.UserPrivilegeCd)
                .Distinct()
                .ToListAsync();

            return (user, permissions);
        }
        public async Task<UserDto?> GetUserByIdAsync(long id, CancellationToken cancellationToken)
        {
            var user = await _dbSet
                .Where(x => x.UserIdentityId == id)
                .Select(UserDto.Projection)
                .FirstOrDefaultAsync(cancellationToken);

            if (user == null) return null;

            var grantedMessage = await _dbContext.DssEmailMessages
                .FirstOrDefaultAsync(x => x.EmailMessageType == EmailMessageTypes.AccessGranted && x.AffectedByUserIdentityId == user.UserIdentityId, cancellationToken);

            if (grantedMessage != null)
            {
                user.AccessGrantedDtm = grantedMessage.UpdDtm;
            }

            return user;
        }

        public async Task<UserDto?> GetUserByGuidAsync(Guid guid, CancellationToken cancellationToken)
        {
            return await _dbSet
                .Where(x => x.UserGuid == guid)
                .Select(UserDto.Projection)
                .FirstOrDefaultAsync(cancellationToken);
        }

        public async Task<UserDto?> GetUserByCurrentUserAsync(CancellationToken cancellationToken)
        {
            var query = _dbSet.AsQueryable();

            if (_currentUser.IsBcServicesCard)
            {
                query = query.Where(x => x.ExternalIdentityCd == _currentUser.ExternalIdentityCd);
            }
            else
            {
                query = query.Where(x => x.UserGuid == _currentUser.UserGuid);
            }

            return await query.Select(UserDto.Projection).FirstOrDefaultAsync(cancellationToken);
        }

        public async Task UpdateUserAsync(UserDto dto, CancellationToken cancellationToken)
        {
            var entity = await _dbSet.FirstAsync(x => x.UserIdentityId == dto.UserIdentityId, cancellationToken);

            entity.UserGuid = dto.UserGuid;
            entity.ExternalIdentityCd = dto.ExternalIdentityCd;
            entity.DisplayNm = dto.DisplayNm;
            entity.IdentityProviderNm = dto.IdentityProviderNm;
            entity.IsEnabled = dto.IsEnabled;
            entity.AccessRequestStatusCd = dto.AccessRequestStatusCd;
            entity.AccessRequestDtm = dto.AccessRequestDtm;
            entity.AccessRequestJustificationTxt = dto.AccessRequestJustificationTxt;
            entity.GivenNm = dto.GivenNm;
            entity.FamilyNm = dto.FamilyNm;
            entity.EmailAddressDsc = dto.EmailAddressDsc;
            entity.BusinessNm = dto.BusinessNm;
            entity.TermsAcceptanceDtm = dto.TermsAcceptanceDtm;
            entity.RepresentedByOrganizationId = dto.RepresentedByOrganizationId;
            entity.UpdDtm = dto.UpdDtm;
        }

        public async Task UpdateUserAsync(UserUpdateDto dto, CancellationToken cancellationToken)
        {
            var userEntity = await _dbSet
                .Include(x => x.DssUserRoleAssignments)
                .FirstAsync(x => x.UserIdentityId == dto.UserIdentityId, cancellationToken);

            userEntity.RepresentedByOrganizationId = dto.RepresentedByOrganizationId;
            userEntity.IsEnabled = dto.IsEnabled;
            userEntity.UpdDtm = dto.UpdDtm ?? default;

            userEntity.DssUserRoleAssignments.Clear();

            var roleCds = dto.RoleCds.Distinct();

            foreach (var roleCd in roleCds)
            {
                var userRole = new DssUserRoleAssignment
                {
                    UserIdentityId = dto.UserIdentityId,
                    UserRoleCd = roleCd
                };

                userEntity.DssUserRoleAssignments.Add(userRole);
            }
        }

        public async Task DenyAccessRequestAsync(AccessRequestDenyDto dto, CancellationToken cancellationToken)
        {
            var entity = await _dbSet.FirstAsync(x => x.UserIdentityId == dto.UserIdentityId, cancellationToken);
            entity.AccessRequestStatusCd = dto.AccessRequestStatusCd;
            entity.UpdDtm = dto.UpdDtm;
        }

        public async Task ApproveAccessRequestAsync(AccessRequestApproveDto dto, string role, CancellationToken cancellationToken)
        {
            var entity = await _dbSet.FirstAsync(x => x.UserIdentityId == dto.UserIdentityId, cancellationToken);
            entity.RepresentedByOrganizationId = dto.RepresentedByOrganizationId;
            entity.AccessRequestStatusCd = dto.AccessRequestStatusCd;
            entity.IsEnabled = dto.IsEnabled;
            entity.UpdDtm = dto.UpdDtm;

            var roleEntity = await _dbContext.DssUserRoles.FirstAsync(x => x.UserRoleCd == role, cancellationToken);
            var userRole = new DssUserRoleAssignment { UserIdentityId = dto.UserIdentityId, UserRoleCd = role };
            entity.DssUserRoleAssignments.Add(userRole);
        }

        public async Task<List<UserDto>> GetAdminUsersAsync(CancellationToken cancellationToken)
        {
            var adminUsers = await _dbContext.DssUserRoles
                .Where(x => x.UserRoleCd == Roles.CeuAdmin)
                .SelectMany(x => x.DssUserRoleAssignments)
                .Select(x => x.UserIdentity)
                .Where(x => x.IsEnabled == true)
                .Select(UserDto.Projection)
                .ToListAsync(cancellationToken);

            return adminUsers;
        }

        public async Task UpdateIsEnabledAsync(UpdateIsEnabledDto dto, CancellationToken cancellationToken)
        {
            var entity = await _dbSet.FirstAsync(x => x.UserIdentityId == dto.UserIdentityId, cancellationToken);
            entity.IsEnabled = dto.IsEnabled;
            entity.UpdDtm = dto.UpdDtm;
        }

        public async Task<List<DropdownStrDto>> GetAccessRequestStatusesAsync(CancellationToken cancellationToken)
        {
            var statuses = await _dbContext.DssAccessRequestStatuses
                .Select(x => new DropdownStrDto { Id = x.AccessRequestStatusCd, Description = x.AccessRequestStatusNm })
                .ToListAsync(cancellationToken);

            return statuses;
        }

        public async Task AcceptTermsConditionsAsync(CancellationToken cancellationToken)
        {
            var entity = await _dbSet.FirstAsync(x => x.UserIdentityId == _currentUser.Id, cancellationToken);

            if(entity != null)
                entity.TermsAcceptanceDtm = DateTime.UtcNow;
        }
        public async Task UpdateUserNamesAsync(long userId, string firstName, string lastName)
        {
            var entity = await _dbSet.FirstAsync(x => x.UserIdentityId == userId);
            entity.FamilyNm = lastName;
            entity.GivenNm = firstName;
        }

        public async Task<DssUserIdentity> CreateApsUserAsync(ApsUserCreateDto dto, CancellationToken cancellationToken)
        {
            dto.FamilyNm = dto.DisplayNm;

            var userEntity = new DssUserIdentity
            {
                UserGuid = Guid.NewGuid(),
                DisplayNm = dto.DisplayNm,
                IdentityProviderNm = dto.IdentityProviderNm,
                IsEnabled = dto.IsEnabled,
                AccessRequestStatusCd = dto.AccessRequestStatusCd,
                AccessRequestDtm = dto.AccessRequestDtm,
                AccessRequestJustificationTxt = dto.AccessRequestJustificationTxt,
                GivenNm = dto.GivenNm,
                FamilyNm = dto.FamilyNm,
                EmailAddressDsc = dto.EmailAddressDsc,
                BusinessNm = dto.BusinessNm,
                TermsAcceptanceDtm = dto.TermsAcceptanceDtm,
                RepresentedByOrganizationId = dto.RepresentedByOrganizationId
            };
            
            var roleCds = dto.RoleCds.Distinct();

            foreach (var roleCd in roleCds)
            {
                userEntity.DssUserRoleAssignments
                    .Add(new DssUserRoleAssignment { UserRoleCd = roleCd });
            }

            await _dbContext.AddAsync(userEntity, cancellationToken);

            return userEntity;
        }

        public async Task<bool> ApsUserExistsAsync(string clientId, CancellationToken cancellationToken)
        {
            return await _dbSet.AnyAsync(x => x.DisplayNm == clientId, cancellationToken);
        }
    }
}
