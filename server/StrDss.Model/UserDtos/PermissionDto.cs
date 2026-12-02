using Facet;
using StrDss.Data.Entities;

namespace StrDss.Model.UserDtos
{
    [Facet(typeof(DssUserPrivilege), Include = [nameof(DssUserPrivilege.UserPrivilegeCd), nameof(DssUserPrivilege.UserPrivilegeNm)])]
    public partial class PermissionDto
    {
    }
}
