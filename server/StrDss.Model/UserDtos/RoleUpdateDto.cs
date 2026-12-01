using Facet;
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
        GenerateToSource = true,
        GenerateProjection = false)]
    public partial class RoleUpdateDto
    {
        public virtual ICollection<string> Permissions { get; set; } = new List<string>();
    }
}
