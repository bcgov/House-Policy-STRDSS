using Facet;
using StrDss.Data.Entities;

namespace StrDss.Model
{
    [Facet(typeof(DssRentalListingContact), exclude: [nameof(DssRentalListingContact.ContactedThroughRentalListing)])]
    public partial class RentalListingContactDto
    {
        public bool HasValidEmail { get; set; }
    }
}
