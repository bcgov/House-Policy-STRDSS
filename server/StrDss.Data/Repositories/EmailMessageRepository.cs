using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StrDss.Common;
using StrDss.Data.Entities;
using StrDss.Model;

namespace StrDss.Data.Repositories
{
    public interface IEmailMessageRepository
    {
        Task AddEmailMessageAsync(DssEmailMessage message, CancellationToken cancellationToken);
        Task<List<DssEmailMessage>> GetTakedownRequestEmailsToBatch();
    }
    internal class EmailMessageRepository : RepositoryBase<DssEmailMessage>, IEmailMessageRepository
    {
        public EmailMessageRepository(DssDbContext dbContext, ICurrentUser currentUser, ILogger<StrDssLogger> logger) 
            : base(dbContext, currentUser, logger)
        {
        }

        public async Task AddEmailMessageAsync(DssEmailMessage message, CancellationToken cancellationToken)
        {
            await _dbSet.AddAsync(message, cancellationToken);
        }

        public async Task<List<DssEmailMessage>> GetTakedownRequestEmailsToBatch()
        {
            return await _dbSet
                .Where(x => x.EmailMessageType == EmailMessageTypes.TakedownRequest && x.BatchingEmailMessageId == null)
                .Include(x => x.RequestingOrganization)
                .ToListAsync();
        }
    }
}
