using Microsoft.EntityFrameworkCore;

namespace MagicEF.Protocol;

/// <summary>
/// Implements repository queries and stages mutations in an injected EF change tracker.
/// </summary>
/// <remarks>This type never calls <see cref="DbContext.SaveChanges()"/> implicitly.</remarks>
public class RepositoryBase<TEntity> : ReadOnlyRepositoryBase<TEntity>, IRepository<TEntity>
    where TEntity : class
{
    public RepositoryBase(DbContext dbContext) : base(dbContext)
    {
    }

    public virtual void Add(TEntity entity)
        => Entities.Add(entity);

    public virtual async Task AddAsync(TEntity entity, CancellationToken cancellationToken = default)
    {
        await Entities.AddAsync(entity, cancellationToken).ConfigureAwait(false);
    }

    public virtual void AddRange(IEnumerable<TEntity> entities)
        => Entities.AddRange(entities);

    public virtual async Task AddRangeAsync(IEnumerable<TEntity> entities, CancellationToken cancellationToken = default)
    {
        await Entities.AddRangeAsync(entities, cancellationToken).ConfigureAwait(false);
    }

    public virtual void Update(TEntity entity)
        => Entities.Update(entity);

    public virtual void UpdateRange(IEnumerable<TEntity> entities)
        => Entities.UpdateRange(entities);

    public virtual void Delete(TEntity entity)
        => Entities.Remove(entity);

    public virtual void DeleteRange(IEnumerable<TEntity> entities)
        => Entities.RemoveRange(entities);
}
