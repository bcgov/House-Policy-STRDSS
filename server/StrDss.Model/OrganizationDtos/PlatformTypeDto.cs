using Facet;
using StrDss.Data.Entities;
using System.Text.Json.Serialization;

namespace StrDss.Model.OrganizationDtos
{
    [Facet(typeof(DssPlatformType), Include = [])]
    public partial class PlatformTypeDto
    {
        [JsonPropertyName("label")]
        [MapFrom(nameof(DssPlatformType.PlatformTypeNm))]
        public string PlatformTypeNm { get; set; } = null!;

        [JsonPropertyName("value")]
        [MapFrom(nameof(DssPlatformType.PlatformType))]
        public string PlatformType { get; set; } = null!;
    } 

        
}
