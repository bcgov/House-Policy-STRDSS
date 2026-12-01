using Facet;
using StrDss.Data.Entities;

namespace StrDss.Model.OrganizationDtos
{
    [Facet(typeof(DssLocalGovVw), Include = [])]
    public partial class LocalGovViewDto
    {
        [MapFrom("OrganizationId ?? 0")]
        public long OrganizationId { get; set; }
        [MapFrom("OrganizationNm ?? null!")]
        public string OrganizationNm { get; set; } = "";
        [MapFrom("OrganizationType ?? null!")]
        public string OrganizationType { get; set; } = "";
        [MapFrom("LocalGovernmentType ?? null!")]
        public string LocalGovernmentType { get; set; } = "";
        [MapFrom("LocalGovernmentTypeNm ?? null!")]
        public string LocalGovernmentTypeNm { get; set; } = "";
        [MapFrom("OrganizationCd ?? null!")]
        public string OrganizationCd { get; set; } = "";
        [MapFrom("BusinessLicenceFormatTxt ?? null!")]
        public string BusinessLicenceFormatTxt { get; set; } = "";
        [MapFrom("UpdDtm ?? default")]
        public DateTime UpdDtm { get; set; }
        public virtual ICollection<JurisdictionsViewDto> Jurisdictions { get; set; } = new List<JurisdictionsViewDto>();
    }
}
