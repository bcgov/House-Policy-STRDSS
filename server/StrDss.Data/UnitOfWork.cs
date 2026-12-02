using Microsoft.EntityFrameworkCore.Storage;
using StrDss.Data.Entities;

namespace StrDss.Data
{
    /// <summary>Exposes operations to save changes and begin a transaction on the underlying database context.</summary>
    public interface IUnitOfWork
    {
        /// <summary>Saves changes made to the underlying database context.</summary>
        void SaveChanges();
        IDbContextTransaction BeginTransaction();

        /// <summary>Asynchronously saves changes made to the underlying database context.</summary>
        Task SaveChangesAsync(CancellationToken cancellationToken);

        /// <summary>Asynchronously begins a transaction on the underlying database context.</summary>
        Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken);
    }

    internal class UnitOfWork : IUnitOfWork
    {
        private readonly DssDbContext _dbContext;

        public UnitOfWork(DssDbContext dbContext)
        {
            _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        }

        public void SaveChanges()
        {
            _dbContext.SaveChanges();
        }

        public IDbContextTransaction BeginTransaction()
        {
            return _dbContext.Database.BeginTransaction();
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            return _dbContext.SaveChangesAsync(cancellationToken);
        }

        public Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken)
        {
            return _dbContext.Database.BeginTransactionAsync(cancellationToken);
        }
    }
}
