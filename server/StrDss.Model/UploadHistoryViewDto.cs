using Facet;
using Facet.Mapping;
using StrDss.Common;
using StrDss.Data.Entities;

namespace StrDss.Model
{
    [Facet(typeof(DssRentalUploadHistoryView), Include = [], Configuration = typeof(UploadHistoryViewDtoMapConfig))]
    public partial class UploadHistoryViewDto
    {
        [MapFrom("UploadDeliveryId ?? 0")]
        public long UploadDeliveryId { get; set; }
        [MapFrom("UploadDeliveryType ?? null!")]
        public string UploadDeliveryType { get; set; } = "";
        public string ReportPeriodYM { get; set; } = "";
        [MapFrom("ProvidingOrganizationId ?? 0")]
        public long ProvidingOrganizationId { get; set; }
        [MapFrom("OrganizationNm ?? null!")]
        public string OrganizationNm { get; set; } = "";
        public DateTime UpdDtm { get; set; }
        [MapFrom("GivenNm ?? null!")]
        public string GivenNm { get; set; } = "";
        [MapFrom("FamilyNm ?? null!")]
        public string FamilyNm { get; set; } = "";
        public int Total { get; set; }
        public int Processed { get; set; }
        public int Errors { get; set; }
        [MapFrom("RegistrationErrors ?? 0")]
        public long RegistrationErrors { get; set; }
        public int Success { get; set; }
        [MapFrom("RegistrationSuccess ?? 0")]
        public long RegistrationSuccess { get; set; }
        [MapFrom("Status ?? null!")]
        public string Status { get; set; } = "";
        [MapFrom("RegistrationStatus ?? null!")]
        public string RegistrationStatus { get; set; } = "";
        [MapFrom("UploadDate ?? default")]
        public DateTime UploadDate { get; set; }
    }

    public class UploadHistoryViewDtoMapConfig : IFacetProjectionMapConfiguration<DssRentalUploadHistoryView, UploadHistoryViewDto>
    {
        public static void ConfigureProjection(IFacetProjectionBuilder<DssRentalUploadHistoryView, UploadHistoryViewDto> builder)
        {
            // [MapFrom] is applied by the generated constructor only, so the query projection needs explicit maps.
            builder.Map(d => d.UploadDeliveryId, s => s.UploadDeliveryId ?? 0);
            builder.Map(d => d.UploadDeliveryType, s => s.UploadDeliveryType ?? null!);
            builder.Map(d => d.ProvidingOrganizationId, s => s.ProvidingOrganizationId ?? 0);
            builder.Map(d => d.OrganizationNm, s => s.OrganizationNm ?? null!);
            builder.Map(d => d.GivenNm, s => s.GivenNm ?? null!);
            builder.Map(d => d.FamilyNm, s => s.FamilyNm ?? null!);
            builder.Map(d => d.RegistrationErrors, s => s.RegistrationErrors ?? 0);
            builder.Map(d => d.RegistrationSuccess, s => s.RegistrationSuccess ?? 0);
            builder.Map(d => d.Status, s => s.Status ?? null!);
            builder.Map(d => d.RegistrationStatus, s => s.RegistrationStatus ?? null!);
            builder.Map(d => d.UploadDate, s => s.UploadDate ?? default);
            builder.Map(d => d.ReportPeriodYM, s => s.ReportPeriodYm.HasValue ? s.ReportPeriodYm.Value.ToString("yyyy-MM") : null!);
            builder.Map(d => d.UpdDtm, s => s.UpdDtm.HasValue ? DateUtils.ConvertUtcToPacificTime(s.UpdDtm.Value) : default);
            builder.Map(d => d.Total, s => (int)(s.Total ?? 0));
            builder.Map(d => d.Processed, s => (int)(s.Processed ?? 0));
            builder.Map(d => d.Errors, s => (int)(s.Errors ?? 0));
            builder.Map(d => d.Success, s => (int)(s.Success ?? 0));
        }
    }
}
