using Facet;
using Facet.Mapping;
using StrDss.Data.Entities;
using StrDss.Model.OrganizationDtos;
using System.Text.Json.Serialization;

namespace StrDss.Model.UserDtos
{
    [Facet(typeof(DssUserIdentity),
        Include = [
            nameof(DssUserIdentity.UserIdentityId),
            nameof(DssUserIdentity.ExternalIdentityCd),
            nameof(DssUserIdentity.DisplayNm),
            nameof(DssUserIdentity.IdentityProviderNm),
            nameof(DssUserIdentity.IsEnabled),
            nameof(DssUserIdentity.AccessRequestStatusCd),
            nameof(DssUserIdentity.AccessRequestDtm),
            nameof(DssUserIdentity.AccessRequestJustificationTxt),
            nameof(DssUserIdentity.GivenNm),
            nameof(DssUserIdentity.FamilyNm),
            nameof(DssUserIdentity.EmailAddressDsc),
            nameof(DssUserIdentity.BusinessNm),
            nameof(DssUserIdentity.TermsAcceptanceDtm),
            nameof(DssUserIdentity.RepresentedByOrganizationId),
            nameof(DssUserIdentity.UpdDtm),
            nameof(DssUserIdentity.RepresentedByOrganization)
        ],
        NestedFacets = [typeof(OrganizationDto)],
        Configuration = typeof(UserDtoMapConfig))]
    public partial class UserDto
    {
        [JsonIgnore]
        [MapFrom(nameof(DssUserIdentity.UserGuid))]
        public Guid UserGuid { get; set; }

        public DateTime? AccessGrantedDtm { get; set; }

        public List<string> RoleCds { get; set; } = new List<string>();
    }

    public class UserDtoMapConfig : IFacetProjectionMapConfiguration<DssUserIdentity, UserDto>
    {
        public static void ConfigureProjection(IFacetProjectionBuilder<DssUserIdentity, UserDto> builder)
        {
            builder.Map(d => d.RoleCds, s => s.DssUserRoleAssignments.Select(x => x.UserRoleCd).ToList());
        }
    }
}
