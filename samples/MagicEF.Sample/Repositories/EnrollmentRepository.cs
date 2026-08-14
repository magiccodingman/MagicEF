using Microsoft.EntityFrameworkCore;

namespace MagicEF.Sample.Repositories;

public class EnrollmentRepository : MagicEF.Protocol.RepositoryBase<Entities.Enrollment>, Interfaces.IEnrollmentRepository
{
    public EnrollmentRepository(SampleDbContext dbContext) : base(dbContext) { }

    public Entities.Enrollment? GetById(long clientId, int programId)
        => GetAll().FirstOrDefault(entity => entity.ClientId == clientId && entity.ProgramId == programId);

    public Task<Entities.Enrollment?> GetByIdAsync(long clientId, int programId, CancellationToken cancellationToken = default)
        => GetAll().FirstOrDefaultAsync(
            entity => entity.ClientId == clientId && entity.ProgramId == programId,
            cancellationToken);
}

