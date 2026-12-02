using Facet;
using StrDss.Data.Entities;

namespace StrDss.Model
{
    [Facet(typeof(DssBusinessLicenceStatusType),
        Include = [
            nameof(DssBusinessLicenceStatusType.LicenceStatusType),
            nameof(DssBusinessLicenceStatusType.LicenceStatusTypeNm),
            nameof(DssBusinessLicenceStatusType.LicenceStatusSortNo)
        ])]
    public partial class LicenceStatus
    {
    }
}
