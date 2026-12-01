using Facet;
using StrDss.Data.Entities;
using System.Text.Json.Serialization;

namespace StrDss.Model.OrganizationDtos
{
    [Facet(typeof(DssOrganizationType), Include = [])]
    public partial class OrganizationTypeDto
    {
        [JsonPropertyName("value")]
        [MapFrom(nameof(DssOrganizationType.OrganizationType))]
        public string OrganizationType { get; set; } = "";
        [JsonPropertyName("label")]
        [MapFrom(nameof(DssOrganizationType.OrganizationTypeNm))]
        public string OrganizationTypeNm { get; set; } = "";
    }
}
