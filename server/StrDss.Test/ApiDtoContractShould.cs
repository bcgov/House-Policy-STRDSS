using System.Reflection;
using StrDss.Model;
using StrDss.Model.OrganizationDtos;
using StrDss.Model.RentalReportDtos;
using StrDss.Model.UserDtos;
using Xunit;

namespace StrDss.Test
{
    /// <summary>
    /// Pins the public shape of DTOs that are returned from (or exported by) the API. These DTOs are
    /// generated with Facet; the property lists below are the contract that was exposed before the
    /// AutoMapper to Facet migration (git tag v1.20.10). If a column is added to the underlying
    /// entity/view, the DTO must not silently pick it up: adding a property here is a deliberate API change
    /// (and means the NSwag client needs to be regenerated).
    /// </summary>
    public class ApiDtoContractShould
    {
        private static readonly string[] RentalListingViewDtoProperties =
        [
            "ActionHistory",
            "AddressChangeHistory",
            "AddressSort1ProvinceCd",
            "AddressSort2LocalityNm",
            "AddressSort3LocalityTypeDsc",
            "AddressSort4StreetNm",
            "AddressSort5StreetTypeDsc",
            "AddressSort6StreetDirectionDsc",
            "AddressSort7CivicNo",
            "AddressSort8UnitNo",
            "AvailableBedroomsQty",
            "BcRegistryNo",
            "BizLicenceInfo",
            "BusinessLicenceExpiryDt",
            "BusinessLicenceId",
            "BusinessLicenceNo",
            "BusinessLicenceNoMatched",
            "EconomicRegionDsc",
            "EffectiveBusinessLicenceNo",
            "EffectiveHostNm",
            "Filtered",
            "HasAtLeastOneValidHostEmail",
            "Hosts",
            "HostsInfo",
            "IsActive",
            "IsBusinessLicenceRequired",
            "IsChangedAddress",
            "IsChangedBusinessLicence",
            "IsEntireUnit",
            "IsLgTransferred",
            "IsMatchCorrected",
            "IsMatchVerified",
            "IsNew",
            "IsPrincipalResidenceRequired",
            "IsTakedownActionSuspended",
            "IsTakenDown",
            "LastActionDtm",
            "LastActionNm",
            "LatestReportPeriodYm",
            "LgTransferDtm",
            "LicenceStatusType",
            "ListingContactNamesTxt",
            "ListingHistory",
            "ListingStatusSortNo",
            "ListingStatusType",
            "ListingStatusTypeNm",
            "ManagingOrganizationId",
            "ManagingOrganizationNm",
            "MatchAddressTxt",
            "MatchScoreAmt",
            "NightsBookedYtdQty",
            "OfferingOrganizationCd",
            "OfferingOrganizationId",
            "OfferingOrganizationNm",
            "OriginalAddressTxt",
            "PlatformListingNo",
            "PlatformListingUrl",
            "RentalListingId",
            "SeparateReservationsYtdQty",
            "TakeDownReason"
        ];

        private static readonly string[] RentalListingExportDtoProperties =
        [
            "AddressSort1ProvinceCd",
            "AddressSort2LocalityNm",
            "AddressSort3LocalityTypeDsc",
            "AddressSort4StreetNm",
            "AddressSort5StreetTypeDsc",
            "AddressSort6StreetDirectionDsc",
            "AddressSort7CivicNo",
            "AddressSort8UnitNo",
            "AvailableBedroomsQty",
            "BcRegistryNo",
            "BusinessLicenceNo",
            "CurrentMonth",
            "EconomicRegionDsc",
            "IsActive",
            "IsBusinessLicenceRequired",
            "IsChangedAddress",
            "IsEntireUnit",
            "IsLgTransferred",
            "IsNew",
            "IsPrincipalResidenceRequired",
            "IsTakenDown",
            "LastActionDtm",
            "LastActionDtm1",
            "LastActionDtm2",
            "LastActionNm",
            "LastActionNm1",
            "LastActionNm2",
            "LatestReportPeriodYm",
            "ListingContactNamesTxt",
            "ListingStatusSortNo",
            "ListingStatusType",
            "ListingStatusTypeNm",
            "ManagingOrganizationId",
            "ManagingOrganizationNm",
            "MatchAddressTxt",
            "MatchScoreAmt",
            "NightsBookedQty00",
            "NightsBookedQty01",
            "NightsBookedQty02",
            "NightsBookedQty03",
            "NightsBookedQty04",
            "NightsBookedQty05",
            "NightsBookedQty06",
            "NightsBookedQty07",
            "NightsBookedQty08",
            "NightsBookedQty09",
            "NightsBookedQty10",
            "NightsBookedQty11",
            "NightsBookedYtdQty",
            "OfferingOrganizationCd",
            "OfferingOrganizationId",
            "OfferingOrganizationNm",
            "OriginalAddressTxt",
            "PlatformListingNo",
            "PlatformListingUrl",
            "PropertyHostEmail",
            "PropertyHostFaxNumber",
            "PropertyHostMailingAddress",
            "PropertyHostName",
            "PropertyHostPhoneNumber",
            "RentalListingId",
            "SeparateReservationsQty00",
            "SeparateReservationsQty01",
            "SeparateReservationsQty02",
            "SeparateReservationsQty03",
            "SeparateReservationsQty04",
            "SeparateReservationsQty05",
            "SeparateReservationsQty06",
            "SeparateReservationsQty07",
            "SeparateReservationsQty08",
            "SeparateReservationsQty09",
            "SeparateReservationsQty10",
            "SeparateReservationsQty11",
            "SeparateReservationsYtdQty",
            "SupplierHost1Email",
            "SupplierHost1FaxNumber",
            "SupplierHost1Id",
            "SupplierHost1MailingAddress",
            "SupplierHost1Name",
            "SupplierHost1PhoneNumber",
            "SupplierHost2Email",
            "SupplierHost2FaxNumber",
            "SupplierHost2Id",
            "SupplierHost2MailingAddress",
            "SupplierHost2Name",
            "SupplierHost2PhoneNumber",
            "SupplierHost3Email",
            "SupplierHost3FaxNumber",
            "SupplierHost3Id",
            "SupplierHost3MailingAddress",
            "SupplierHost3Name",
            "SupplierHost3PhoneNumber",
            "SupplierHost4Email",
            "SupplierHost4FaxNumber",
            "SupplierHost4Id",
            "SupplierHost4MailingAddress",
            "SupplierHost4Name",
            "SupplierHost4PhoneNumber",
            "SupplierHost5Email",
            "SupplierHost5FaxNumber",
            "SupplierHost5Id",
            "SupplierHost5MailingAddress",
            "SupplierHost5Name",
            "SupplierHost5PhoneNumber",
            "TakeDownReason"
        ];

        private static readonly string[] BizLicenceDtoProperties =
        [
            "AffectedByPhysicalAddressId",
            "AvailableBedroomsQty",
            "BusinessLicenceId",
            "BusinessLicenceNo",
            "BusinessNm",
            "BusinessOperatorEmailAddressDsc",
            "BusinessOperatorNm",
            "BusinessOperatorPhoneNo",
            "BusinessOwnerEmailAddressDsc",
            "BusinessOwnerNm",
            "BusinessOwnerPhoneNo",
            "ExpiryDt",
            "InfractionDt",
            "InfractionTxt",
            "IsOwnerLivingOnsite",
            "IsOwnerPropertyTenant",
            "IsPrincipalResidence",
            "LicenceStatus",
            "LicenceStatusType",
            "LicenceTypeTxt",
            "MailingCityNm",
            "MailingPostalCd",
            "MailingProvinceCd",
            "MailingStreetAddressTxt",
            "MaxGuestsAllowedQty",
            "PhysicalRentalAddressTxt",
            "PropertyFolioNo",
            "PropertyLegalDescriptionTxt",
            "PropertyParcelIdentifierNo",
            "PropertyZoneTxt",
            "ProvidingOrganizationId",
            "RestrictionTxt",
            "UpdDtm",
            "UpdUserGuid"
        ];

        private static readonly string[] PlatformViewDtoProperties =
        [
            "IsActive",
            "ManagingOrganizationId",
            "OrganizationCd",
            "OrganizationId",
            "OrganizationNm",
            "OrganizationType",
            "PlatformType",
            "PrimaryNoticeOfTakedownContactEmail",
            "PrimaryNoticeOfTakedownContactId",
            "PrimaryTakedownRequestContactEmail",
            "PrimaryTakedownRequestContactId",
            "SecondaryNoticeOfTakedownContactEmail",
            "SecondaryNoticeOfTakedownContactId",
            "SecondaryTakedownRequestContactEmail",
            "SecondaryTakedownRequestContactId",
            "Subsidiaries",
            "UpdDtm",
            "UpdUserDisplayNm",
            "UpdUserFamilyNm",
            "UpdUserGivenNm",
            "UpdUserGuid"
        ];

        private static readonly string[] UserListtDtoProperties =
        [
            "AccessRequestDtm",
            "AccessRequestJustificationTxt",
            "AccessRequestStatusCd",
            "BusinessNm",
            "EmailAddressDsc",
            "FamilyNm",
            "GivenNm",
            "IdentityProviderNm",
            "IsEnabled",
            "OrganizationCd",
            "OrganizationNm",
            "OrganizationType",
            "RepresentedByOrganizationId",
            "TermsAcceptanceDtm",
            "UpdDtm",
            "UserIdentityId"
        ];

        private static readonly string[] RentalListingContactDtoProperties =
        [
            "ContactedThroughRentalListingId",
            "EmailAddressDsc",
            "FaxNo",
            "FullAddressTxt",
            "FullNm",
            "HasValidEmail",
            "IsPropertyOwner",
            "ListingContactNbr",
            "PhoneNo",
            "RentalListingContactId",
            "SupplierHostNo",
            "UpdDtm",
            "UpdUserGuid"
        ];

        public static TheoryData<Type, string[]> Contracts => new()
        {
            { typeof(RentalListingViewDto), RentalListingViewDtoProperties },
            { typeof(RentalListingExportDto), RentalListingExportDtoProperties },
            { typeof(BizLicenceDto), BizLicenceDtoProperties },
            { typeof(PlatformViewDto), PlatformViewDtoProperties },
            { typeof(UserListtDto), UserListtDtoProperties },
            { typeof(RentalListingContactDto), RentalListingContactDtoProperties },
        };

        [Theory]
        [MemberData(nameof(Contracts))]
        public void ExposeExactlyTheExpectedProperties(Type dtoType, string[] expected)
        {
            var actual = dtoType
                .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Select(p => p.Name)
                .OrderBy(n => n, StringComparer.Ordinal)
                .ToArray();

            var sortedExpected = expected.OrderBy(n => n, StringComparer.Ordinal).ToArray();

            var unexpected = actual.Except(sortedExpected).ToArray();
            var missing = sortedExpected.Except(actual).ToArray();

            Assert.True(
                unexpected.Length == 0 && missing.Length == 0,
                $"{dtoType.Name} contract changed. Unexpected: [{string.Join(", ", unexpected)}]. Missing: [{string.Join(", ", missing)}].");
        }
    }
}