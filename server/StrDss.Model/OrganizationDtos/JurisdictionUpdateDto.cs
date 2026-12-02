using Facet;
using StrDss.Data.Entities;

namespace StrDss.Model.OrganizationDtos
{
    [Facet(typeof(DssOrganization),
        Include = [
            nameof(DssOrganization.ManagingOrganizationId),
            nameof(DssOrganization.IsPrincipalResidenceRequired),
            nameof(DssOrganization.IsStrProhibited),
            nameof(DssOrganization.IsBusinessLicenceRequired),
            nameof(DssOrganization.EconomicRegionDsc),
            nameof(DssOrganization.IsStraaExempt),
            nameof(DssOrganization.IsActive),
            nameof(DssOrganization.UpdDtm)
        ],
        GenerateToSource = true,
        GenerateProjection = false)]
    public partial class JurisdictionUpdateDto
    {
        public long OrganizationId { get; set; }
    }
}
