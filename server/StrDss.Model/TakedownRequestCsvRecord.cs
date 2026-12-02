using CsvHelper;

namespace StrDss.Model
{
    [CsvRecord]
    public partial class TakedownRequestCsvRecord
    {
        public string Url { get; set; } = "";
        public string ListingId { get; set; } = "";
        public string RequestedBy { get; set; } = "";
        public string TakedownRequest { get; set; } = "";
        public string TakedownRequestDetail { get; set; } = "";
    }
}
