namespace MagicEF.Protocol;

/// <summary>
/// Provides queries and change-tracker staging operations for an entity type.
/// </summary>
/// <remarks>
/// Mutation methods do not persist changes. Use the context-specific
/// <see cref="IDataSession{TContext}"/> to save the complete application operation.
/// </remarks>
public interface IRepository<TEntity> : IReadOnlyRepository<TEntity> where TEntity : class
{
    void Add(TEntity entity);
    Task AddAsync(TEntity entity, CancellationToken cancellationToken = default);
    void AddRange(IEnumerable<TEntity> entities);
    Task AddRangeAsync(IEnumerable<TEntity> entities, CancellationToken cancellationToken = default);
    void Update(TEntity entity);
    void UpdateRange(IEnumerable<TEntity> entities);
    void Delete(TEntity entity);
    void DeleteRange(IEnumerable<TEntity> entities);
}
