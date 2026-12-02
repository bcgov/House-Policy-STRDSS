using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StrDss.Common;
using StrDss.Data.Entities;
using StrDss.Model;
using System.Diagnostics;
using System.Linq.Expressions;

namespace StrDss.Data.Repositories
{
    public interface IRepositoryBase<TEntity>
        where TEntity : class
    {
        Task<PagedDto<TOutput>> PageAsync<TInput, TOutput>(IQueryable<TInput> list, int pageSize, int pageNumber, string orderBy, string direction, Expression<Func<TInput, TOutput>> projection, CancellationToken cancellationToken, string extraSort = "", bool count = true);
    }
    internal class RepositoryBase<TEntity> : IRepositoryBase<TEntity>
        where TEntity : class
    {
        protected DbSet<TEntity> _dbSet { get; private set; }

        protected ICurrentUser _currentUser;
        protected ILogger<StrDssLogger> _logger;

        protected DssDbContext _dbContext { get; private set; }

        public RepositoryBase(DssDbContext dbContext, ICurrentUser currentUser, ILogger<StrDssLogger> logger)
        {
            _dbContext = dbContext;
            _dbSet = _dbContext.Set<TEntity>();
            _currentUser = currentUser;
            _logger = logger;
        }

        /// <summary>
        /// Creates a new, untracked instance holding a copy of the entity's mapped column values. Navigation properties are not copied.
        /// </summary>
        protected T CopyEntityValues<T>(T entity) where T : class
        {
            return (T)_dbContext.Entry(entity).CurrentValues.ToObject();
        }

        public async Task<PagedDto<TOutput>> PageAsync<TInput, TOutput>(IQueryable<TInput> list, int pageSize, int pageNumber, string orderBy, string direction, Expression<Func<TInput, TOutput>> projection, CancellationToken cancellationToken, string extraSort = "", bool count = true)
        {
            var stopwatch = Stopwatch.StartNew();
            int? totalRecords = null;

            if (count) totalRecords = await list.CountAsync(cancellationToken);

            if (pageNumber <= 0) pageNumber = 1;

            var sort = "";

            if (extraSort.IsEmpty())
            {
                sort = $"{orderBy} {direction}";
            }
            else if (orderBy.IsNotEmpty())
            {
                sort = $"{orderBy} {direction}, {extraSort}";
            }
            else
            {
                sort = $"{extraSort}";
            }

            var pagedList = list.DynamicOrderBy($"{sort}") as IQueryable<TInput>;

            if (pageSize > 0)
            {
                var skipRecordCount = (pageNumber - 1) * pageSize;
                pagedList = pagedList.Skip(skipRecordCount)
                    .Take(pageSize);
            }

            stopwatch.Stop();

            _logger.LogDebug($"Get Data - Counting Data. Page Size: {pageSize}, Page Number: {pageNumber}, Time: {stopwatch.Elapsed.TotalSeconds} seconds");

            stopwatch.Restart();

            var outputList = await pagedList.Select(projection).ToListAsync(cancellationToken);

            stopwatch.Stop();

            _logger.LogDebug($"Get Data  Getting Data. Time: {stopwatch.Elapsed.TotalSeconds} seconds");

            var pagedDTO = new PagedDto<TOutput>
            {
                SourceList = outputList,
                PageInfo = new PageInfo
                {
                    PageNumber = pageNumber,
                    PageSize = pageSize,
                    TotalCount = totalRecords,
                    OrderBy = orderBy,
                    Direction = direction,
                    ItemCount = outputList.Count
                }
            };

            return pagedDTO;
        }
    }
}
