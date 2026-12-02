using Facet;
using Facet.Mapping;
using StrDss.Common;
using StrDss.Data.Entities;

namespace StrDss.Model
{
    [Facet(typeof(DssBusinessLicence),
        exclude: [
            nameof(DssBusinessLicence.AffectedByPhysicalAddress),
            nameof(DssBusinessLicence.DssRentalListings),
            nameof(DssBusinessLicence.LicenceStatusTypeNavigation),
            nameof(DssBusinessLicence.ProvidingOrganization)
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
