using Facet;
using StrDss.Data.Entities;

namespace StrDss.Model.OrganizationDtos
{
    [Facet(typeof(DssPlatformVw),
        Include = [
            nameof(DssPlatformVw.ManagingOrganizationId),
            nameof(DssPlatformVw.IsActive),
            nameof(DssPlatformVw.PlatformType),
            nameof(DssPlatformVw.UpdUserGuid),
            nameof(DssPlatformVw.UpdUserDisplayNm),
            nameof(DssPlatformVw.UpdUserGivenNm),
            nameof(DssPlatformVw.UpdUserFamilyNm),
            nameof(DssPlatformVw.PrimaryNoticeOfTakedownContactId),
            nameof(DssPlatformVw.PrimaryNoticeOfTakedownContactEmail),
            nameof(DssPlatformVw.PrimaryTakedownRequestContactId),
            nameof(DssPlatformVw.PrimaryTakedownRequestContactEmail),
            nameof(DssPlatformVw.SecondaryNoticeOfTakedownContactId),
            nameof(DssPlatformVw.SecondaryNoticeOfTakedownContactEmail),
            nameof(DssPlatformVw.SecondaryTakedownRequestContactId),
            nameof(DssPlatformVw.SecondaryTakedownRequestContactEmail)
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
