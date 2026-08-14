using MagicEF.Protocol;
using Microsoft.EntityFrameworkCore;

namespace MagicEF.Protocol.Tests;

public sealed class RepositoryBaseTests
{
    [Fact]
    public async Task CrudMethodsSaveImmediatelyAndQueriesShareInjectedContext()
    {
        var options = new DbContextOptionsBuilder<TestContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var context = new TestContext(options);
        var repository = new RepositoryBase<Widget>(context);
        var widget = new Widget { Name = "one" };

        await repository.AddAsync(widget);
        Assert.Equal(1, await context.Widgets.CountAsync());
        Assert.Same(widget, await repository.GetAll().SingleAsync());

        widget.Name = "two";
        await repository.UpdateAsync(widget);
        Assert.Equal("two", await repository.GetAllNoTracking().Select(item => item.Name).SingleAsync());

        await repository.DeleteAsync(widget);
        Assert.Empty(await repository.GetAll().ToListAsync());
    }

    private sealed class TestContext(DbContextOptions<TestContext> options) : DbContext(options)
    {
        public DbSet<Widget> Widgets => Set<Widget>();
    }

    private sealed class Widget
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }
}

