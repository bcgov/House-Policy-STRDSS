using Facet;
using StrDss.Data.Entities;
using System.Text.Json.Serialization;

namespace StrDss.Model.OrganizationDtos
{
    [Facet(typeof(DssLocalGovernmentType), Include = [])]
    public partial class LocalGovTypeDto
    {
        [JsonPropertyName("value")]
        [MapFrom(nameof(DssLocalGovernmentType.LocalGovernmentType))]
        public string LocalGovernmentType { get; set; } = null!;
        [JsonPropertyName("label")]
        [MapFrom(nameof(DssLocalGovernmentType.LocalGovernmentTypeNm))]
        public string LocalGovernmentTypeNm { get; set; } = null!;
        [JsonPropertyName("sort")]
        [MapFrom(nameof(DssLocalGovernmentType.LocalGovernmentTypeSortNo))]
        public short? LocalGovernmentTypeSortNo { get; set; }
    }
}
