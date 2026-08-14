using Microsoft.EntityFrameworkCore;

namespace MagicEF.Protocol;

public interface IReadOnlyRepository<TEntity> where TEntity : class
{
    IQueryable<TEntity> GetAll();

    IQueryable<TEntity> GetAllNoTracking();
}

public class ReadOnlyRepositoryBase<TEntity> : IReadOnlyRepository<TEntity> where TEntity : class
{
    protected ReadOnlyRepositoryBase(DbContext dbContext)
    {
        DbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    protected DbContext DbContext { get; }

    protected DbSet<TEntity> Entities => DbContext.Set<TEntity>();

    public virtual IQueryable<TEntity> GetAll() => Entities;

    public virtual IQueryable<TEntity> GetAllNoTracking() => Entities.AsNoTracking();
}

