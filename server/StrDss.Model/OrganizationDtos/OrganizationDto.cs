using Facet;
using StrDss.Data.Entities;
using System.Text.Json.Serialization;

namespace StrDss.Model.OrganizationDtos
{
    [Facet(typeof(DssOrganization),
        Include = [
            nameof(DssOrganization.OrganizationType),
            nameof(DssOrganization.OrganizationCd),
            nameof(DssOrganization.EconomicRegionDsc),
            nameof(DssOrganization.LocalGovernmentType),
            nameof(DssOrganization.ManagingOrganizationId),
            nameof(DssOrganization.UpdDtm),
            nameof(DssOrganization.UpdUserGuid),
            nameof(DssOrganization.IsLgParticipating),
            nameof(DssOrganization.IsPrincipalResidenceRequired),
            nameof(DssOrganization.IsBusinessLicenceRequired),
            nameof(DssOrganization.IsStrProhibited),
            nameof(DssOrganization.IsStraaExempt),
            nameof(DssOrganization.IsActive),
            nameof(DssOrganization.PlatformType),
            nameof(DssOrganization.BusinessLicenceFormatTxt)
        ],
        NestedFacets = [typeof(ContactPersonDto)])]
    public partial class OrganizationDto
    {
        [JsonPropertyName("value")]
        [MapFrom(nameof(DssOrganization.OrganizationId))]
        public long OrganizationId { get; set; }

        [JsonPropertyName("label")]
        [MapFrom(nameof(DssOrganization.OrganizationNm))]
        public string OrganizationNm { get; set; } = null!;

        [JsonIgnore]
        [MapFrom(nameof(DssOrganization.AreaGeometry), IncludeInProjection = false)]
        public NetTopologySuite.Geometries.Geometry? AreaGeometry { get; set; }

        /// <remarks>
        /// Not part of <see cref="Projection"/>; repositories load contacts separately when a caller needs them.
        /// </remarks>
        [MapFrom(nameof(DssOrganization.DssOrganizationContactPeople), IncludeInProjection = false)]
        public virtual ICollection<ContactPersonDto> ContactPeople { get; set; } = new List<ContactPersonDto>();
    }
}
