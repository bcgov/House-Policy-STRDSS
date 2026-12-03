using Facet;
using StrDss.Data.Entities;

namespace StrDss.Model.RentalReportDtos
{
    [Facet(typeof(DssRentalListingVw),
        Include = [
            nameof(DssRentalListingVw.RentalListingId),
            nameof(DssRentalListingVw.ListingStatusType),
            nameof(DssRentalListingVw.ListingStatusTypeNm),
            nameof(DssRentalListingVw.LatestReportPeriodYm),
            nameof(DssRentalListingVw.IsActive),
            nameof(DssRentalListingVw.IsNew),
            nameof(DssRentalListingVw.IsTakenDown),
            nameof(DssRentalListingVw.IsLgTransferred),
            nameof(DssRentalListingVw.IsChangedAddress),
            nameof(DssRentalListingVw.OfferingOrganizationId),
            nameof(DssRentalListingVw.OfferingOrganizationCd),
            nameof(DssRentalListingVw.OfferingOrganizationNm),
            nameof(DssRentalListingVw.PlatformListingNo),
            nameof(DssRentalListingVw.PlatformListingUrl),
            nameof(DssRentalListingVw.OriginalAddressTxt),
            nameof(DssRentalListingVw.IsMatchCorrected),
            nameof(DssRentalListingVw.IsMatchVerified),
            nameof(DssRentalListingVw.MatchScoreAmt),
            nameof(DssRentalListingVw.MatchAddressTxt),
            nameof(DssRentalListingVw.AddressSort1ProvinceCd),
            nameof(DssRentalListingVw.AddressSort2LocalityNm),
            nameof(DssRentalListingVw.AddressSort3LocalityTypeDsc),
            nameof(DssRentalListingVw.AddressSort4StreetNm),
            nameof(DssRentalListingVw.AddressSort5StreetTypeDsc),
            nameof(DssRentalListingVw.AddressSort6StreetDirectionDsc),
            nameof(DssRentalListingVw.AddressSort7CivicNo),
            nameof(DssRentalListingVw.AddressSort8UnitNo),
            nameof(DssRentalListingVw.ListingContactNamesTxt),
            nameof(DssRentalListingVw.ManagingOrganizationId),
            nameof(DssRentalListingVw.ManagingOrganizationNm),
            nameof(DssRentalListingVw.EconomicRegionDsc),
            nameof(DssRentalListingVw.IsPrincipalResidenceRequired),
            nameof(DssRentalListingVw.IsBusinessLicenceRequired),
            nameof(DssRentalListingVw.IsEntireUnit),
            nameof(DssRentalListingVw.AvailableBedroomsQty),
            nameof(DssRentalListingVw.BusinessLicenceNo),
            nameof(DssRentalListingVw.BcRegistryNo),
            nameof(DssRentalListingVw.LastActionNm),
            nameof(DssRentalListingVw.LastActionDtm),
            nameof(DssRentalListingVw.BusinessLicenceId),
            nameof(DssRentalListingVw.BusinessLicenceNoMatched),
            nameof(DssRentalListingVw.BusinessLicenceExpiryDt),
            nameof(DssRentalListingVw.LicenceStatusType),
            nameof(DssRentalListingVw.EffectiveBusinessLicenceNo),
            nameof(DssRentalListingVw.EffectiveHostNm),
            nameof(DssRentalListingVw.IsChangedBusinessLicence),
            nameof(DssRentalListingVw.LgTransferDtm),
            nameof(DssRentalListingVw.TakeDownReason),
            nameof(DssRentalListingVw.IsTakedownActionSuspended)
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
