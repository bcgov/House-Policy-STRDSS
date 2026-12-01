using Facet;
using StrDss.Data.Entities;

namespace StrDss.Model.OrganizationDtos
{
    [Facet(typeof(DssOrganizationContactPerson),
        Include = [
            nameof(DssOrganizationContactPerson.OrganizationContactPersonId),
            nameof(DssOrganizationContactPerson.GivenNm),
            nameof(DssOrganizationContactPerson.FamilyNm),
            nameof(DssOrganizationContactPerson.PhoneNo),
            nameof(DssOrganizationContactPerson.EmailAddressDsc),
            nameof(DssOrganizationContactPerson.ContactedThroughOrganizationId),
            nameof(DssOrganizationContactPerson.EmailMessageType),
            nameof(DssOrganizationContactPerson.UpdDtm),
            nameof(DssOrganizationContactPerson.UpdUserGuid)
        ])]
    public partial class ContactPersonDto
    {
        [MapFrom("IsPrimary ?? false")]
        public bool IsPrimary { get; set; }
    }
}
