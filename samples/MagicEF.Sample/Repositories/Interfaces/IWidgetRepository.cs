#nullable enable

namespace MagicEF.Sample.Repositories.Interfaces;

public interface IWidgetRepository : global::MagicEF.Protocol.IRepository<global::MagicEF.Sample.Entities.Widget>
{
    global::MagicEF.Sample.Entities.Widget? GetById(long id);
    global::System.Threading.Tasks.Task<global::MagicEF.Sample.Entities.Widget?> GetByIdAsync(
        long id,
        global::System.Threading.CancellationToken cancellationToken = default);
}

