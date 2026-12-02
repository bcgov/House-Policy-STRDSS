using Facet;
using StrDss.Data.Entities;

namespace StrDss.Model.OrganizationDtos
{
    [Facet(typeof(DssOrganization),
        Include = [
            nameof(DssOrganization.OrganizationNm),
            nameof(DssOrganization.UpdDtm),
            nameof(DssOrganization.IsActive),
            nameof(DssOrganization.PlatformType)
        ],
        GenerateToSource = true,
        GenerateProjection = false)]
    public partial class PlatformUpdateDto : IPlatformUpdateDto
    {
        public long OrganizationId { get; set; }
        public string? PrimaryNoticeOfTakedownContactEmail { get; set; }
        public string? PrimaryTakedownRequestContactEmail { get; set; }
        public string? SecondaryNoticeOfTakedownContactEmail { get; set; }
        public string? SecondaryTakedownRequestContactEmail { get; set; }
    }
}
