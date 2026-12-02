using Facet;
using StrDss.Data.Entities;

namespace StrDss.Model.OrganizationDtos
{
    [Facet(typeof(DssOrganization),
        Include = [
            nameof(DssOrganization.OrganizationCd),
            nameof(DssOrganization.OrganizationNm),
            nameof(DssOrganization.PlatformType),
            nameof(DssOrganization.UpdDtm)
        ],
        GenerateToSource = true,
        GenerateProjection = false)]
    public partial class PlatformCreateDto : IPlatformCreateDto
    {
        [MapFrom(nameof(DssOrganization.IsActive), Reversible = true)]
        public bool? IsActive { get; set; } = true;

        public string? PrimaryNoticeOfTakedownContactEmail { get; set; }
        public string? PrimaryTakedownRequestContactEmail { get; set; }
        public string? SecondaryNoticeOfTakedownContactEmail { get; set; }
        public string? SecondaryTakedownRequestContactEmail { get; set; }
    }
}
