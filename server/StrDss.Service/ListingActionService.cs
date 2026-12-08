using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using StrDss.Common;
using StrDss.Data;
using StrDss.Data.Entities;
using StrDss.Data.Repositories;
using StrDss.Model;

namespace StrDss.Service
{
    public interface IListingActionService
    {
        Task RecordActionAsync(RecordListingActionDto dto, CancellationToken cancellationToken);
        (string ShortNm, string LongNm) ResolveDisplayLabels(string actionType, string? takedownReason);
    }

    internal class ListingActionService : ServiceBase, IListingActionService
    {
        private readonly IListingActionRepository _listingActionRepo;

        public ListingActionService(
            ICurrentUser currentUser,
            IFieldValidatorService validator,
            IUnitOfWork unitOfWork,
            IHttpContextAccessor httpContextAccessor,
            ILogger<StrDssLogger> logger,
            IListingActionRepository listingActionRepo)
            : base(currentUser, validator, unitOfWork, httpContextAccessor, logger)
        {
            _listingActionRepo = listingActionRepo;
        }

        public async Task RecordActionAsync(RecordListingActionDto dto, CancellationToken cancellationToken)
        {
            if (dto.SourceEmailMessageId != null
                && await _listingActionRepo.ActionExistsForEmailAsync(dto.SourceEmailMessageId.Value, cancellationToken))
            {
                return;
            }

            var (shortNm, longNm) = ResolveDisplayLabels(dto.ListingActionType, dto.TakedownReason);

            var action = new DssRentalListingAction
            {
                RentalListingId = dto.RentalListingId,
                ListingActionType = dto.ListingActionType,
                ActionDtm = dto.ActionDtm ?? DateTime.UtcNow,
                ActionShortNm = shortNm,
                ActionLongNm = longNm,
                TakedownReason = dto.ListingActionType == ListingActionTypes.PlatformTakedown ? dto.TakedownReason : null,
                InitiatingUserIdentityId = dto.InitiatingUserIdentityId,
                SourceEmailMessageId = dto.SourceEmailMessageId
            };

            await _listingActionRepo.AddActionAsync(action, cancellationToken);
        }

        public (string ShortNm, string LongNm) ResolveDisplayLabels(string actionType, string? takedownReason)
        {
            return actionType switch
            {
                ListingActionTypes.NonComplianceNotice => ("Notice of Non-compliance", "Notice of Non-compliance"),
                ListingActionTypes.TakedownRequest => ("Takedown Request", "Takedown Request"),
                ListingActionTypes.ComplianceOrder => ("Compliance Order", "Compliance Order"),
                ListingActionTypes.PlatformTakedown when takedownReason == TakeDownReasonStatus.LGRequest
                    => ("Takedown Reported", "Takedown Reported: LG Request"),
                ListingActionTypes.PlatformTakedown when takedownReason == TakeDownReasonStatus.InvalidRegistration
                    => ("Reg Check Failed", "Takedown Reported: Registration Check Failed"),
                ListingActionTypes.PlatformTakedown => ("Takedown Reported", "Takedown Reported"),
                ListingActionTypes.LgTransfer => ("Transferred to Local Government", "Transferred to Local Government"),
                ListingActionTypes.NoticeOfTakedown => ("Notice of Takedown", "Notice of Takedown"),
                ListingActionTypes.DelistingWarning => ("Delisting Warning", "Delisting Warning"),
                ListingActionTypes.DelistingRequest => ("Delisting Request", "Delisting Request"),
                _ => (actionType.ToLowerInvariant(), actionType)
            };
        }
    }
}
