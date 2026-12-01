using Facet;
using StrDss.Data.Entities;

namespace StrDss.Model
{
    [Facet(typeof(DssBusinessLicence),
        Include = [
            nameof(DssBusinessLicence.BusinessLicenceId),
            nameof(DssBusinessLicence.BusinessLicenceNo),
            nameof(DssBusinessLicence.PhysicalRentalAddressTxt),
            nameof(DssBusinessLicence.ProvidingOrganizationId)
        ])]
    public partial class BizLicenceSearchDto
    {
    }
}
