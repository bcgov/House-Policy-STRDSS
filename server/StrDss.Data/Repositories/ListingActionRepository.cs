using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StrDss.Common;
using StrDss.Data.Entities;
using StrDss.Model;

namespace StrDss.Data.Repositories
{
    public interface IListingActionRepository
    {
        Task AddActionAsync(DssRentalListingAction action, CancellationToken cancellationToken);
        Task<bool> ActionExistsForEmailAsync(long emailMessageId, CancellationToken cancellationToken);
    }

    internal class ListingActionRepository : RepositoryBase<DssRentalListingAction>, IListingActionRepository
    {
        public ListingActionRepository(DssDbContext dbContext, ICurrentUser currentUser, ILogger<StrDssLogger> logger)
            : base(dbContext, currentUser, logger)
        {
        }

        public async Task AddActionAsync(DssRentalListingAction action, CancellationToken cancellationToken)
        {
            await _dbSet.AddAsync(action, cancellationToken);
        }

        public async Task<bool> ActionExistsForEmailAsync(long emailMessageId, CancellationToken cancellationToken)
        {
            return await _dbContext.DssRentalListingActions
                .AnyAsync(x => x.SourceEmailMessageId == emailMessageId, cancellationToken);
        }
    }
}
