using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StrDss.Common;
using StrDss.Data.Entities;
using StrDss.Model;

namespace StrDss.Data.Repositories
{
    public interface IListingActionRepository
    {
        Task AddActionAsync(DssRentalListingAction action);
        Task<bool> ActionExistsForEmailAsync(long emailMessageId);
    }

    internal class ListingActionRepository : RepositoryBase<DssRentalListingAction>, IListingActionRepository
    {
        public ListingActionRepository(DssDbContext dbContext, ICurrentUser currentUser, ILogger<StrDssLogger> logger)
            : base(dbContext, currentUser, logger)
        {
        }

        public async Task AddActionAsync(DssRentalListingAction action)
        {
            await _dbSet.AddAsync(action);
        }

        public async Task<bool> ActionExistsForEmailAsync(long emailMessageId)
        {
            return await _dbContext.DssRentalListingActions
                .AnyAsync(x => x.SourceEmailMessageId == emailMessageId);
        }
    }
}
