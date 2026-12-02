using Facet;
using StrDss.Data.Entities;

namespace StrDss.Model.OrganizationDtos
{
    [Facet(typeof(DssPlatformVw),
        exclude: [
            nameof(DssPlatformVw.OrganizationId),
            nameof(DssPlatformVw.OrganizationType),
            nameof(DssPlatformVw.OrganizationCd),
            nameof(DssPlatformVw.OrganizationNm),
            nameof(DssPlatformVw.UpdDtm),
            nameof(DssPlatformVw.PlatformTypeNm)
        ])]
    public partial class PlatformViewDto
    {
        [MapFrom("OrganizationId ?? 0")]
        public long OrganizationId { get; set; }

        [MapFrom("OrganizationType ?? null!")]
        public string OrganizationType { get; set; } = null!;

        [MapFrom("OrganizationCd ?? null!")]
        public string OrganizationCd { get; set; } = null!;

        [MapFrom("OrganizationNm ?? null!")]
        public string OrganizationNm { get; set; } = null!;

        [MapFrom("UpdDtm ?? default")]
        public DateTime UpdDtm { get; set; }

        public virtual ICollection<PlatformViewDto> Subsidiaries { get; set; } = new List<PlatformViewDto>();
    }
}
