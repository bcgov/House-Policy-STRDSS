using Facet;
using StrDss.Data.Entities;

namespace StrDss.Model.UserDtos
{
    [Facet(typeof(DssUserIdentity),
        Include = [
            nameof(DssUserIdentity.UserGuid),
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
            nameof(DssUserIdentity.RepresentedByOrganizationId)
        ],
        GenerateToSource = true,
        GenerateProjection = false)]
    public partial class UserCreateDto
    {
    }
}
