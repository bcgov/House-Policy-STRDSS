using Facet;
using StrDss.Data.Entities;
using System.Text.Json.Serialization;

namespace StrDss.Model.OrganizationDtos
{
    [Facet(typeof(DssOrganization),
        Include = [
            nameof(DssOrganization.OrganizationId),
            nameof(DssOrganization.OrganizationNm),
            nameof(DssOrganization.ManagingOrganizationId),
            nameof(DssOrganization.IsPrincipalResidenceRequired),
            nameof(DssOrganization.IsStrProhibited),
            nameof(DssOrganization.IsBusinessLicenceRequired),
            nameof(DssOrganization.IsStraaExempt),
            nameof(DssOrganization.EconomicRegionDsc),
            nameof(DssOrganization.IsActive),
            nameof(DssOrganization.UpdDtm)
        ])]
    public partial class JurisdictionsViewDto
    {
        [JsonPropertyName("shapeFileId")]
        [MapFrom(nameof(DssOrganization.OrganizationCd))]
        public string OrganizationCd { get; set; } = null!;
    }
}
