using Facet;
using StrDss.Data.Entities;
using System.Text.Json.Serialization;

namespace StrDss.Model.OrganizationDtos
{
    [Facet(typeof(DssEconomicRegion), Include = [])]
    public partial class EconomicRegionDto
    {
        [JsonPropertyName("value")]
        [MapFrom(nameof(DssEconomicRegion.EconomicRegionDsc))]
        public string EconomicRegionDsc { get; set; } = null!;
        [JsonPropertyName("label")]
        [MapFrom(nameof(DssEconomicRegion.EconomicRegionNm))]
        public string EconomicRegionNm { get; set; } = null!;
        [JsonPropertyName("sort")]
        [MapFrom(nameof(DssEconomicRegion.EconomicRegionSortNo))]
        public short? EconomicRegionSortNo { get; set; }
    }
}
