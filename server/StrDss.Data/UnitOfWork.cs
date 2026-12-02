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
    }
}
