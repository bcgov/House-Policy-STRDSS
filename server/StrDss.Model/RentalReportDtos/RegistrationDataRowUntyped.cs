using CsvHelper;

namespace StrDss.Model.RentalReportDtos
{
    [CsvRecord]
    public partial class RegistrationDataRowUntyped
    {
        [CsvColumn("rpt_period", Optional = true)]
        public string RptPeriod { get; set; } = "";

        [CsvColumn("org_cd", Optional = true)]
        public string OrgCd { get; set; } = "";

        [CsvColumn("listing_id", Optional = true)]
        public string ListingId { get; set; } = "";

        [CsvColumn("listing_url", Optional = true)]
        public string ListingUrl { get; set; } = "";

        [CsvColumn("reg_no", Optional = true)]
        public string RegNo { get; set; } = "";

        [CsvColumn("rental_unit", Optional = true)]
        public string RentalUnit { get; set; } = "";

        [CsvColumn("rental_street", Optional = true)]
        public string RentalStreet { get; set; } = "";

        [CsvColumn("rental_postal", Optional = true)]
        public string RentalPostal { get; set; } = "";

        [CsvColumn("rental_address", Optional = true)]
        public string RentalAddress { get; set; } = "";

        [CsvColumn("bus_lic_no", Optional = true)]
        public string BusLicNo { get; set; } = "";

        [CsvColumn("bc_reg_no", Optional = true)]
        public string BcRegNo { get; set; } = "";

        [CsvColumn("is_entire_unit", Optional = true)]
        public string IsEntireUnit { get; set; } = "";

        [CsvColumn("bedrooms_qty", Optional = true)]
        public string BedroomsQty { get; set; } = "";

        [CsvColumn("nights_booked_qty", Optional = true)]
        public string NightsBookedQty { get; set; } = "";

        [CsvColumn("reservations_qty", Optional = true)]
        public string ReservationsQty { get; set; } = "";

        [CsvColumn("property_host_nm", Optional = true)]
        public string PropertyHostNm { get; set; } = "";

        [CsvColumn("property_host_email", Optional = true)]
        public string PropertyHostEmail { get; set; } = "";

        [CsvColumn("property_host_phone", Optional = true)]
        public string PropertyHostPhone { get; set; } = "";

        [CsvColumn("property_host_fax", Optional = true)]
        public string PropertyHostFax { get; set; } = "";

        [CsvColumn("property_host_address", Optional = true)]
        public string PropertyHostAddress { get; set; } = "";

        [CsvColumn("supplier_host_1_nm", Optional = true)]
        public string SupplierHost1Nm { get; set; } = "";

        [CsvColumn("supplier_host_1_email", Optional = true)]
        public string SupplierHost1Email { get; set; } = "";

        [CsvColumn("supplier_host_1_phone", Optional = true)]
        public string SupplierHost1Phone { get; set; } = "";

        [CsvColumn("supplier_host_1_fax", Optional = true)]
        public string SupplierHost1Fax { get; set; } = "";

        [CsvColumn("supplier_host_1_address", Optional = true)]
        public string SupplierHost1Address { get; set; } = "";

        [CsvColumn("supplier_host_1_id", Optional = true)]
        public string SupplierHost1Id { get; set; } = "";

        [CsvColumn("supplier_host_2_nm", Optional = true)]
        public string SupplierHost2Nm { get; set; } = "";

        [CsvColumn("supplier_host_2_email", Optional = true)]
        public string SupplierHost2Email { get; set; } = "";

        [CsvColumn("supplier_host_2_phone", Optional = true)]
        public string SupplierHost2Phone { get; set; } = "";

        [CsvColumn("supplier_host_2_fax", Optional = true)]
        public string SupplierHost2Fax { get; set; } = "";

        [CsvColumn("supplier_host_2_address", Optional = true)]
        public string SupplierHost2Address { get; set; } = "";

        [CsvColumn("supplier_host_2_id", Optional = true)]
        public string SupplierHost2Id { get; set; } = "";

        [CsvColumn("supplier_host_3_nm", Optional = true)]
        public string SupplierHost3Nm { get; set; } = "";

        [CsvColumn("supplier_host_3_email", Optional = true)]
        public string SupplierHost3Email { get; set; } = "";

        [CsvColumn("supplier_host_3_phone", Optional = true)]
        public string SupplierHost3Phone { get; set; } = "";

        [CsvColumn("supplier_host_3_fax", Optional = true)]
        public string SupplierHost3Fax { get; set; } = "";

        [CsvColumn("supplier_host_3_address", Optional = true)]
        public string SupplierHost3Address { get; set; } = "";

        [CsvColumn("supplier_host_3_id", Optional = true)]
        public string SupplierHost3Id { get; set; } = "";

        [CsvColumn("supplier_host_4_nm", Optional = true)]
        public string SupplierHost4Nm { get; set; } = "";

        [CsvColumn("supplier_host_4_email", Optional = true)]
        public string SupplierHost4Email { get; set; } = "";

        [CsvColumn("supplier_host_4_phone", Optional = true)]
        public string SupplierHost4Phone { get; set; } = "";

        [CsvColumn("supplier_host_4_fax", Optional = true)]
        public string SupplierHost4Fax { get; set; } = "";

        [CsvColumn("supplier_host_4_address", Optional = true)]
        public string SupplierHost4Address { get; set; } = "";

        [CsvColumn("supplier_host_4_id", Optional = true)]
        public string SupplierHost4Id { get; set; } = "";

        [CsvColumn("supplier_host_5_nm", Optional = true)]
        public string SupplierHost5Nm { get; set; } = "";

        [CsvColumn("supplier_host_5_email", Optional = true)]
        public string SupplierHost5Email { get; set; } = "";

        [CsvColumn("supplier_host_5_phone", Optional = true)]
        public string SupplierHost5Phone { get; set; } = "";

        [CsvColumn("supplier_host_5_fax", Optional = true)]
        public string SupplierHost5Fax { get; set; } = "";

        [CsvColumn("supplier_host_5_address", Optional = true)]
        public string SupplierHost5Address { get; set; } = "";

        [CsvColumn("supplier_host_5_id", Optional = true)]
        public string SupplierHost5Id { get; set; } = "";
    }
}
