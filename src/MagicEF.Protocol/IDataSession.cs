using Microsoft.EntityFrameworkCore;

namespace MagicEF.Protocol;

/// <summary>
/// Saves all pending changes in the scoped <typeparamref name="TContext"/> shared by MagicEF repositories.
/// </summary>
public interface IDataSession<TContext> where TContext : DbContext
{
    /// <summary>Saves all pending changes and returns the number of state entries written.</summary>
    int SaveChanges();

    /// <summary>
    /// Saves all pending changes and returns the number of state entries written.
    /// Persistence and concurrency exceptions are raised at this boundary.
    /// </summary>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

internal sealed class EfDataSession<TContext>(TContext dbContext) : IDataSession<TContext>
    where TContext : DbContext
{
    private readonly TContext _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));

    public int SaveChanges() => _dbContext.SaveChanges();

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        => _dbContext.SaveChangesAsync(cancellationToken);
}
