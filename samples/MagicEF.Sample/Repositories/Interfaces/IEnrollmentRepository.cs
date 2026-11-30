#nullable enable

namespace MagicEF.Sample.Repositories.Interfaces;

public interface IEnrollmentRepository : global::MagicEF.Protocol.IRepository<global::MagicEF.Sample.Entities.Enrollment>
{
    global::MagicEF.Sample.Entities.Enrollment? GetById(long clientId, int programId);
    global::System.Threading.Tasks.Task<global::MagicEF.Sample.Entities.Enrollment?> GetByIdAsync(
        long clientId,
        int programId,
        global::System.Threading.CancellationToken cancellationToken = default);
}

