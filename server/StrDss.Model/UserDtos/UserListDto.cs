using Facet;
using StrDss.Data.Entities;

namespace StrDss.Model.UserDtos
{
    [Facet(typeof(DssUserIdentityView),
        exclude: [
            nameof(DssUserIdentityView.UserIdentityId),
            nameof(DssUserIdentityView.IsEnabled),
            nameof(DssUserIdentityView.AccessRequestStatusCd),
            nameof(DssUserIdentityView.IdentityProviderNm),
            nameof(DssUserIdentityView.OrganizationType),
            nameof(DssUserIdentityView.OrganizationCd),
            nameof(DssUserIdentityView.OrganizationNm),
            nameof(DssUserIdentityView.UpdDtm)
        ])]
    public partial class UserListtDto
    {
        [MapFrom("UserIdentityId ?? 0")]
        public long UserIdentityId { get; set; }

        [MapFrom("IsEnabled ?? false")]
        public bool IsEnabled { get; set; }

        [MapFrom("AccessRequestStatusCd ?? null!")]
        public string AccessRequestStatusCd { get; set; } = null!;

        [MapFrom("IdentityProviderNm ?? null!")]
        public string IdentityProviderNm { get; set; } = null!;

        [MapFrom("OrganizationType ?? null!")]
        public string OrganizationType { get; set; } = null!;

        [MapFrom("OrganizationCd ?? null!")]
        public string OrganizationCd { get; set; } = null!;

        [MapFrom("OrganizationNm ?? null!")]
        public string OrganizationNm { get; set; } = null!;

        [MapFrom("UpdDtm ?? default")]
        public DateTime UpdDtm { get; set; }
    }
}
