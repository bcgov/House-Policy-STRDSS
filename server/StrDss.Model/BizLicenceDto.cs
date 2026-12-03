using Facet;
using Facet.Mapping;
using StrDss.Common;
using StrDss.Data.Entities;

namespace StrDss.Model
{
    [Facet(typeof(DssBusinessLicence),
        Include = [
            nameof(DssBusinessLicence.BusinessLicenceId),
            nameof(DssBusinessLicence.BusinessLicenceNo),
            nameof(DssBusinessLicence.ExpiryDt),
            nameof(DssBusinessLicence.PhysicalRentalAddressTxt),
            nameof(DssBusinessLicence.LicenceTypeTxt),
            nameof(DssBusinessLicence.RestrictionTxt),
            nameof(DssBusinessLicence.BusinessNm),
            nameof(DssBusinessLicence.MailingStreetAddressTxt),
            nameof(DssBusinessLicence.MailingCityNm),
            nameof(DssBusinessLicence.MailingProvinceCd),
            nameof(DssBusinessLicence.MailingPostalCd),
            nameof(DssBusinessLicence.BusinessOwnerNm),
            nameof(DssBusinessLicence.BusinessOwnerPhoneNo),
            nameof(DssBusinessLicence.BusinessOwnerEmailAddressDsc),
            nameof(DssBusinessLicence.BusinessOperatorNm),
            nameof(DssBusinessLicence.BusinessOperatorPhoneNo),
            nameof(DssBusinessLicence.BusinessOperatorEmailAddressDsc),
            nameof(DssBusinessLicence.InfractionTxt),
            nameof(DssBusinessLicence.InfractionDt),
            nameof(DssBusinessLicence.PropertyZoneTxt),
            nameof(DssBusinessLicence.AvailableBedroomsQty),
            nameof(DssBusinessLicence.MaxGuestsAllowedQty),
            nameof(DssBusinessLicence.IsPrincipalResidence),
            nameof(DssBusinessLicence.IsOwnerLivingOnsite),
            nameof(DssBusinessLicence.IsOwnerPropertyTenant),
            nameof(DssBusinessLicence.PropertyFolioNo),
            nameof(DssBusinessLicence.PropertyParcelIdentifierNo),
            nameof(DssBusinessLicence.PropertyLegalDescriptionTxt),
            nameof(DssBusinessLicence.LicenceStatusType),
            nameof(DssBusinessLicence.ProvidingOrganizationId),
            nameof(DssBusinessLicence.AffectedByPhysicalAddressId),
            nameof(DssBusinessLicence.UpdDtm),
            nameof(DssBusinessLicence.UpdUserGuid)
        ],
        NestedFacets = [typeof(LicenceStatus)],
        Configuration = typeof(BizLicenceDtoMapConfig))]
    public partial class BizLicenceDto
    {
        [MapFrom(nameof(DssBusinessLicence.LicenceStatusTypeNavigation))]
        public virtual LicenceStatus LicenceStatus { get; set; } = null!;
    }

    public class BizLicenceDtoMapConfig : IFacetProjectionMapConfiguration<DssBusinessLicence, BizLicenceDto>
    {
        public static void ConfigureProjection(IFacetProjectionBuilder<DssBusinessLicence, BizLicenceDto> builder)
        {
            builder.Map(d => d.UpdDtm, s => DateUtils.ConvertUtcToPacificTime(s.UpdDtm));
        }
    }
}
