using Facet;
using Facet.Mapping;
using StrDss.Common;
using StrDss.Data.Entities;
using System.Linq.Expressions;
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
        /// <summary>
        /// The extract file (zip). This is deliberately NOT part of the generated Facet <c>Projection</c> (it is not in
        /// <c>Include</c> and has no <c>[MapFrom]</c>), so list queries never load the blob.
        /// Use <see cref="ProjectionWithSourceBin"/> when the file contents are needed (downloads).
        /// </summary>
        [JsonIgnore]
        public byte[]? SourceBin { get; set; }

        /// <summary>
        /// Explicit projection that includes <see cref="SourceBin"/>. Written by hand so the download path does not
        /// depend on how the Facet generator handles <c>[MapFrom]</c> members in query projections.
        /// </summary>
        public static Expression<Func<DssRentalListingExtract, RentalListingExtractDto>> ProjectionWithSourceBin =>
            x => new RentalListingExtractDto
            {
                RentalListingExtractId = x.RentalListingExtractId,
                RentalListingExtractNm = x.RentalListingExtractNm,
                IsPrRequirementFiltered = x.IsPrRequirementFiltered,
                FilteringOrganizationId = x.FilteringOrganizationId,
                UpdDtm = DateUtils.ConvertUtcToPacificTime(x.UpdDtm),
                SourceBin = x.SourceBin
            };
    }

    public class RentalListingExtractDtoMapConfig : IFacetProjectionMapConfiguration<DssRentalListingExtract, RentalListingExtractDto>
    {
        public static void ConfigureProjection(IFacetProjectionBuilder<DssRentalListingExtract, RentalListingExtractDto> builder)
        {
            builder.Map(d => d.UpdDtm, s => DateUtils.ConvertUtcToPacificTime(s.UpdDtm));
        }
    }
}
