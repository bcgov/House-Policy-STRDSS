using Facet;
using StrDss.Data.Entities;

namespace StrDss.Model.RentalReportDtos
{
    [Facet(typeof(DssRentalListingVw),
        exclude: [
            nameof(DssRentalListingVw.ListingStatusSortNo),
            nameof(DssRentalListingVw.NightsBookedYtdQty),
            nameof(DssRentalListingVw.SeparateReservationsYtdQty)
        ])]
    public partial class RentalListingViewDto
    {
        [MapFrom(nameof(DssRentalListingVw.ListingStatusSortNo))]
        public int? ListingStatusSortNo { get; set; }

        [MapFrom(nameof(DssRentalListingVw.NightsBookedYtdQty))]
        public int? NightsBookedYtdQty { get; set; }

        [MapFrom(nameof(DssRentalListingVw.SeparateReservationsYtdQty))]
        public int? SeparateReservationsYtdQty { get; set; }

        public bool HasAtLeastOneValidHostEmail { get; set; }
        public List<HostInfo> HostsInfo { get; set; } = new List<HostInfo>();
        public BizLicenceDto? BizLicenceInfo { get; set; }
        public bool Filtered { get; set; } = true;
        public virtual ICollection<RentalListingContactDto> Hosts { get; set; } = new List<RentalListingContactDto>();
        public virtual ICollection<ListingHistoryDto> ListingHistory { get; set; } = new List<ListingHistoryDto>();
        public virtual ICollection<ActionHistoryDto> ActionHistory { get; set; } = new List<ActionHistoryDto>();
        public virtual ICollection<AddressChangeHistoryDto> AddressChangeHistory { get; set; } = new List<AddressChangeHistoryDto>();
    }

    public class HostInfo
    {
        public string Host { get; set; } = "";
        public bool HasValidEmail { get; set; }
    }
}
