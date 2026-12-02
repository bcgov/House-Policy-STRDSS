using CsvHelper;

namespace StrDss.Model
{
    [CsvRecord]
    public partial class BizLicenceRowUntyped
    {
        [CsvColumn("org_cd", Optional = true)]
        public string OrgCd { get; set; }

        [CsvColumn("bus_lic_no", Optional = true)]
        public string BusinessLicenceNo { get; set; }

        [CsvColumn("bus_lic_exp_dt", Optional = true)]
        public string ExpiryDt { get; set; } 

        [CsvColumn("rental_address", Optional = true)]
        public string PhysicalRentalAddressTxt { get; set; }

        [CsvColumn("bus_lic_status", Optional = true)]
        public string LicenceStatusType { get; set; }

        [CsvColumn("bus_lic_type", Optional = true)]
        public string LicenceTypeTxt { get; set; }

        [CsvColumn("restriction_txt", Optional = true)]
        public string RestrictionTxt { get; set; }

        [CsvColumn("business_nm", Optional = true)]
        public string BusinessNm { get; set; }

        [CsvColumn("mail_street_addr_txt", Optional = true)]
        public string MailingStreetAddressTxt { get; set; }

        [CsvColumn("mail_city_nm", Optional = true)]
        public string MailingCityNm { get; set; }

        [CsvColumn("mail_province_cd", Optional = true)]
        public string MailingProvinceCd { get; set; }

        [CsvColumn("postal_cd", Optional = true)]
        public string MailingPostalCd { get; set; }

        [CsvColumn("owner_nm", Optional = true)]
        public string BusinessOwnerNm { get; set; }

        [CsvColumn("owner_phone", Optional = true)]
        public string BusinessOwnerPhoneNo { get; set; }

        [CsvColumn("owner_email", Optional = true)]
        public string BusinessOwnerEmailAddressDsc { get; set; }

        [CsvColumn("operator_nm", Optional = true)]
        public string BusinessOperatorNm { get; set; }

        [CsvColumn("operator_phone", Optional = true)]
        public string BusinessOperatorPhoneNo { get; set; }

        [CsvColumn("operator_email", Optional = true)]
        public string BusinessOperatorEmailAddressDsc { get; set; }

        [CsvColumn("infraction_txt", Optional = true)]
        public string InfractionTxt { get; set; }

        [CsvColumn("infraction_dt", Optional = true)]
        public string InfractionDt { get; set; }

        [CsvColumn("property_zone_txt", Optional = true)]
        public string PropertyZoneTxt { get; set; }

        [CsvColumn("bedrooms_qty", Optional = true)]
        public string AvailableBedroomsQty { get; set; }

        [CsvColumn("max_guests_qty", Optional = true)]
        public string MaxGuestsAllowedQty { get; set; }

        [CsvColumn("is_principal_res_yn", Optional = true)]
        public string IsPrincipalResidence { get; set; }

        [CsvColumn("is_owner_onsite_yn", Optional = true)]
        public string IsOwnerLivingOnsite { get; set; }

        [CsvColumn("is_owner_tenant_yn", Optional = true)]
        public string IsOwnerPropertyTenant { get; set; }

        [CsvColumn("folio_no", Optional = true)]
        public string PropertyFolioNo { get; set; }

        [CsvColumn("pid_no", Optional = true)]
        public string PropertyParcelIdentifierNo { get; set; }

        [CsvColumn("legal_desc_txt", Optional = true)]
        public string PropertyLegalDescriptionTxt { get; set; }
    }
}

