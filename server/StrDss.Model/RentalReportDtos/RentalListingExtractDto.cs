using Facet;
using Facet.Mapping;
using StrDss.Common;
using StrDss.Data.Entities;
using System.Text.Json.Serialization;

namespace StrDss.Model.RentalReportDtos
{
    [Facet(typeof(DssRentalListingExtract),
        Include = [
            nameof(DssRentalListingExtract.RentalListingExtractId),
            nameof(DssRentalListingExtract.RentalListingExtractNm),
            nameof(DssRentalListingExtract.IsPrRequirementFiltered),
            nameof(DssRentalListingExtract.FilteringOrganizationId),
            nameof(DssRentalListingExtract.UpdDtm)
        ],
        Configuration = typeof(RentalListingExtractDtoMapConfig))]
    public partial class RentalListingExtractDto
    {
        [JsonIgnore]
        [MapFrom(nameof(DssRentalListingExtract.SourceBin))]
        public byte[]? SourceBin { get; set; }
    }

    public class RentalListingExtractDtoMapConfig : IFacetProjectionMapConfiguration<DssRentalListingExtract, RentalListingExtractDto>
    {
        public static void ConfigureProjection(IFacetProjectionBuilder<DssRentalListingExtract, RentalListingExtractDto> builder)
        {
            builder.Map(d => d.UpdDtm, s => DateUtils.ConvertUtcToPacificTime(s.UpdDtm));
        }
    }
}
