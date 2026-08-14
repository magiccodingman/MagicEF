using Microsoft.EntityFrameworkCore;

namespace MagicEF.Protocol;

public class RepositoryBase<TEntity> : ReadOnlyRepositoryBase<TEntity>, IRepository<TEntity>
    where TEntity : class
{
    public RepositoryBase(DbContext dbContext) : base(dbContext)
    {
    }

    public virtual void Add(TEntity entity)
    {
        Entities.Add(entity);
        DbContext.SaveChanges();
    }

    public virtual async Task AddAsync(TEntity entity, CancellationToken cancellationToken = default)
    {
        await Entities.AddAsync(entity, cancellationToken).ConfigureAwait(false);
        await DbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public virtual void AddRange(IEnumerable<TEntity> entities)
    {
        Entities.AddRange(entities);
        DbContext.SaveChanges();
    }

    public virtual async Task AddRangeAsync(IEnumerable<TEntity> entities, CancellationToken cancellationToken = default)
    {
        await Entities.AddRangeAsync(entities, cancellationToken).ConfigureAwait(false);
        await DbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public virtual void Update(TEntity entity)
    {
        Entities.Update(entity);
        DbContext.SaveChanges();
    }

    public virtual Task UpdateAsync(TEntity entity, CancellationToken cancellationToken = default)
    {
        Entities.Update(entity);
        return DbContext.SaveChangesAsync(cancellationToken);
    }

    public virtual void UpdateRange(IEnumerable<TEntity> entities)
    {
        Entities.UpdateRange(entities);
        DbContext.SaveChanges();
    }

    public virtual Task UpdateRangeAsync(IEnumerable<TEntity> entities, CancellationToken cancellationToken = default)
    {
        Entities.UpdateRange(entities);
        return DbContext.SaveChangesAsync(cancellationToken);
    }

    public virtual void Delete(TEntity entity)
    {
        Entities.Remove(entity);
        DbContext.SaveChanges();
    }

    public virtual Task DeleteAsync(TEntity entity, CancellationToken cancellationToken = default)
    {
        Entities.Remove(entity);
        return DbContext.SaveChangesAsync(cancellationToken);
    }

    public virtual void DeleteRange(IEnumerable<TEntity> entities)
    {
        Entities.RemoveRange(entities);
        DbContext.SaveChanges();
    }

    public virtual Task DeleteRangeAsync(IEnumerable<TEntity> entities, CancellationToken cancellationToken = default)
    {
        Entities.RemoveRange(entities);
        return DbContext.SaveChangesAsync(cancellationToken);
    }
}

