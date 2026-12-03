using Facet;
using StrDss.Data.Entities;

namespace StrDss.Model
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
            nameof(DssRentalListingVw.TakeDownReason)
        ])]
    public partial class RentalListingExportDto
    {
        [MapFrom(nameof(DssRentalListingVw.ListingStatusSortNo))]
        public int? ListingStatusSortNo { get; set; }

        [MapFrom(nameof(DssRentalListingVw.NightsBookedYtdQty))]
        public long? NightsBookedYtdQty { get; set; }

        [MapFrom(nameof(DssRentalListingVw.SeparateReservationsYtdQty))]
        public long? SeparateReservationsYtdQty { get; set; }

        #region Extra Columns
        public string? CurrentMonth { get; set; }
        public long? NightsBookedQty00 { get; set; }
        public long? NightsBookedQty01 { get; set; }
        public long? NightsBookedQty02 { get; set; }
        public long? NightsBookedQty03 { get; set; }
        public long? NightsBookedQty04 { get; set; }
        public long? NightsBookedQty05 { get; set; }
        public long? NightsBookedQty06 { get; set; }
        public long? NightsBookedQty07 { get; set; }
        public long? NightsBookedQty08 { get; set; }
        public long? NightsBookedQty09 { get; set; }
        public long? NightsBookedQty10 { get; set; }
        public long? NightsBookedQty11 { get; set; }

        public long? SeparateReservationsQty00 { get; set; }
        public long? SeparateReservationsQty01 { get; set; }
        public long? SeparateReservationsQty02 { get; set; }
        public long? SeparateReservationsQty03 { get; set; }
        public long? SeparateReservationsQty04 { get; set; }
        public long? SeparateReservationsQty05 { get; set; }
        public long? SeparateReservationsQty06 { get; set; }
        public long? SeparateReservationsQty07 { get; set; }
        public long? SeparateReservationsQty08 { get; set; }
        public long? SeparateReservationsQty09 { get; set; }
        public long? SeparateReservationsQty10 { get; set; }
        public long? SeparateReservationsQty11 { get; set; }

        public string? PropertyHostName { get; set; }
        public string? PropertyHostEmail { get; set; }
        public string? PropertyHostPhoneNumber { get; set; }
        public string? PropertyHostFaxNumber { get; }
        public string? PropertyHostMailingAddress { get; set; }

        public string? SupplierHost1Name { get; set; }
        public string? SupplierHost1Email { get; set; }
        public string? SupplierHost1PhoneNumber { get; set; }
        public string? SupplierHost1FaxNumber { get; }
        public string? SupplierHost1MailingAddress { get; set; }
        public string? SupplierHost1Id { get; }

        public string? SupplierHost2Name { get; set; }
        public string? SupplierHost2Email { get; set; }
        public string? SupplierHost2PhoneNumber { get; set; }
        public string? SupplierHost2FaxNumber { get; }
        public string? SupplierHost2MailingAddress { get; set; }
        public string? SupplierHost2Id { get; }

        public string? SupplierHost3Name { get; set; }
        public string? SupplierHost3Email { get; set; }
        public string? SupplierHost3PhoneNumber { get; set; }
        public string? SupplierHost3FaxNumber { get; }
        public string? SupplierHost3MailingAddress { get; set; }
        public string? SupplierHost3Id { get; }

        public string? SupplierHost4Name { get; set; }
        public string? SupplierHost4Email { get; set; }
        public string? SupplierHost4PhoneNumber { get; set; }
        public string? SupplierHost4FaxNumber { get; }
        public string? SupplierHost4MailingAddress { get; set; }
        public string? SupplierHost4Id { get; }

        public string? SupplierHost5Name { get; set; }
        public string? SupplierHost5Email { get; set; }
        public string? SupplierHost5PhoneNumber { get; set; }
        public string? SupplierHost5FaxNumber { get; }
        public string? SupplierHost5MailingAddress { get; set; }
        public string? SupplierHost5Id { get; }

        public string? LastActionNm1 { get; set; }

        public DateTime? LastActionDtm1 { get; set; }

        public string? LastActionNm2 { get; set; }

        public DateTime? LastActionDtm2 { get; set; }

        #endregion

        #region Setters

        public static readonly Action<RentalListingExportDto, short?>[] NightsBookedSetters = new Action<RentalListingExportDto, short?>[]
        {
            (l, v) => l.NightsBookedQty00 = v,
            (l, v) => l.NightsBookedQty01 = v,
            (l, v) => l.NightsBookedQty02 = v,
            (l, v) => l.NightsBookedQty03 = v,
            (l, v) => l.NightsBookedQty04 = v,
            (l, v) => l.NightsBookedQty05 = v,
            (l, v) => l.NightsBookedQty06 = v,
            (l, v) => l.NightsBookedQty07 = v,
            (l, v) => l.NightsBookedQty08 = v,
            (l, v) => l.NightsBookedQty09 = v,
            (l, v) => l.NightsBookedQty10 = v,
            (l, v) => l.NightsBookedQty11 = v
        };

        public static readonly Action<RentalListingExportDto, short?>[] SeparateReservationsSetters = new Action<RentalListingExportDto, short?>[]
        {
            (l, v) => l.SeparateReservationsQty00 = v,
            (l, v) => l.SeparateReservationsQty01 = v,
            (l, v) => l.SeparateReservationsQty02 = v,
            (l, v) => l.SeparateReservationsQty03 = v,
            (l, v) => l.SeparateReservationsQty04 = v,
            (l, v) => l.SeparateReservationsQty05 = v,
            (l, v) => l.SeparateReservationsQty06 = v,
            (l, v) => l.SeparateReservationsQty07 = v,
            (l, v) => l.SeparateReservationsQty08 = v,
            (l, v) => l.SeparateReservationsQty09 = v,
            (l, v) => l.SeparateReservationsQty10 = v,
            (l, v) => l.SeparateReservationsQty11 = v
        };

        public static readonly Action<RentalListingExportDto, string?>[] PropertyHostNameSetters = new Action<RentalListingExportDto, string?>[]
        {
            (l, v) => l.PropertyHostName = v,
            (l, v) => l.SupplierHost1Name = v,
            (l, v) => l.SupplierHost2Name = v,
            (l, v) => l.SupplierHost3Name = v,
            (l, v) => l.SupplierHost4Name = v,
            (l, v) => l.SupplierHost5Name = v
        };

        public static readonly Action<RentalListingExportDto, string?>[] PropertyHostEmailSetters = new Action<RentalListingExportDto, string?>[]
        {
            (l, v) => l.PropertyHostEmail = v,
            (l, v) => l.SupplierHost1Email = v,
            (l, v) => l.SupplierHost2Email = v,
            (l, v) => l.SupplierHost3Email = v,
            (l, v) => l.SupplierHost4Email = v,
            (l, v) => l.SupplierHost5Email = v
        };

        public static readonly Action<RentalListingExportDto, string?>[] PropertyHostPhoneNumberSetters = new Action<RentalListingExportDto, string?>[]
        {
            (l, v) => l.PropertyHostPhoneNumber = v,
            (l, v) => l.SupplierHost1PhoneNumber = v,
            (l, v) => l.SupplierHost2PhoneNumber = v,
            (l, v) => l.SupplierHost3PhoneNumber = v,
            (l, v) => l.SupplierHost4PhoneNumber = v,
            (l, v) => l.SupplierHost5PhoneNumber = v
        };

        public static readonly Action<RentalListingExportDto, string?>[] PropertyHostMailingAddressSetters = new Action<RentalListingExportDto, string?>[]
        {
            (l, v) => l.PropertyHostMailingAddress = v,
            (l, v) => l.SupplierHost1MailingAddress = v,
            (l, v) => l.SupplierHost2MailingAddress = v,
            (l, v) => l.SupplierHost3MailingAddress = v,
            (l, v) => l.SupplierHost4MailingAddress = v,
            (l, v) => l.SupplierHost5MailingAddress = v
        };

        #endregion
    }

}
