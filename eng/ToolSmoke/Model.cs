using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace MagicEF.ToolSmoke;

public class Widget
{
    public long Id { get; set; }
}

public sealed class SmokeDbContext(DbContextOptions<SmokeDbContext> options) : DbContext(options)
{
    public DbSet<Widget> Widgets => Set<Widget>();
}

public sealed class SmokeDbContextFactory : IDesignTimeDbContextFactory<SmokeDbContext>
{
    public SmokeDbContext CreateDbContext(string[] args)
        => new(new DbContextOptionsBuilder<SmokeDbContext>()
            .UseInMemoryDatabase("MagicEF.ToolSmoke")
            .Options);
}

