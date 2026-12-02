using Facet;
using Facet.Mapping;
using StrDss.Data.Entities;

namespace StrDss.Model.UserDtos
{
    [Facet(typeof(DssUserRole),
        Include = [
            nameof(DssUserRole.UserRoleCd),
            nameof(DssUserRole.UserRoleNm),
            nameof(DssUserRole.UserRoleDsc),
            nameof(DssUserRole.UpdDtm)
        ],
        Configuration = typeof(RoleDtoMapConfig))]
    public partial class RoleDto
    {
        public virtual ICollection<PermissionDto> Permissions { get; set; } = new List<PermissionDto>();
        public bool IsReferenced { get; set; }
    }

    public class RoleDtoMapConfig : IFacetProjectionMapConfiguration<DssUserRole, RoleDto>
    {
        public static void ConfigureProjection(IFacetProjectionBuilder<DssUserRole, RoleDto> builder)
        {
            builder.Map(d => d.Permissions, s => s.DssUserRolePrivileges
                .Select(x => x.UserPrivilegeCdNavigation)
                .AsQueryable()
                .Select(PermissionDto.Projection)
                .ToList());
            builder.Map(d => d.IsReferenced, s => s.DssUserRoleAssignments.Any());
        }
    }
}
