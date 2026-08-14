using Microsoft.EntityFrameworkCore;

namespace MagicEF.Sample.Repositories;

public class WidgetRepository : MagicEF.Protocol.RepositoryBase<Entities.Widget>, Interfaces.IWidgetRepository
{
    public WidgetRepository(SampleDbContext dbContext) : base(dbContext) { }

    public Entities.Widget? GetById(long id) => GetAll().FirstOrDefault(entity => entity.Id == id);

    public Task<Entities.Widget?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
        => GetAll().FirstOrDefaultAsync(entity => entity.Id == id, cancellationToken);
}

