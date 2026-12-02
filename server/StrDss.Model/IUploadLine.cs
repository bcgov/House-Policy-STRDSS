using CsvHelper;

namespace StrDss.Model
{
    [CsvRecord]
    public partial class UploadLine
    {
        [CsvColumn("rpt_period", Optional = true)]
        public string RptPeriod { get; set; } = "";
        [CsvColumn("rpt_type", Optional = true)]
        public string RptType { get; set; } = "";
        [CsvColumn("org_cd", Optional = true)]
        public string OrgCd { get; set; } = "";
        [CsvColumn("listing_id", Optional = true)]
        public string ListingId { get; set; } = "";
        [CsvColumn("bus_lic_no", Optional = true)]
        public string BusinessLicenceNo { get; set; } = "";
        [CsvColumn("reason", Optional = true)]
        public string TakeDownReason { get; set; } = "";
        [CsvColumn("reg_no", Optional = true)]
        public string RegNo { get; set; } = "";
        [CsvColumn("bc_reg_no", Optional = true)]
        public string BcRegNo { get; set; } = "";
        [CsvColumn("rental_street", Optional = true)]
        public string RentalStreet { get; set; } = "";
        [CsvColumn("rental_postal", Optional = true)]
        public string RentalPostal { get; set; } = "";
        [CsvColumn("rental_address", Optional = true)]
        public string RentalAddress { get; set; } = "";
    }
}
