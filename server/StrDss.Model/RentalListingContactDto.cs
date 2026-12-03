using Facet;
using StrDss.Data.Entities;

namespace StrDss.Model
{
    [Facet(typeof(DssRentalListingContact),
        Include = [
            nameof(DssRentalListingContact.RentalListingContactId),
            nameof(DssRentalListingContact.IsPropertyOwner),
            nameof(DssRentalListingContact.ListingContactNbr),
            nameof(DssRentalListingContact.SupplierHostNo),
            nameof(DssRentalListingContact.FullNm),
            nameof(DssRentalListingContact.PhoneNo),
            nameof(DssRentalListingContact.FaxNo),
            nameof(DssRentalListingContact.FullAddressTxt),
            nameof(DssRentalListingContact.EmailAddressDsc),
            nameof(DssRentalListingContact.ContactedThroughRentalListingId),
            nameof(DssRentalListingContact.UpdDtm),
            nameof(DssRentalListingContact.UpdUserGuid)
        ])]
    public partial class RentalListingContactDto
    {
        public bool HasValidEmail { get; set; }
    }
}
