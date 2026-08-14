using MagicEF.Protocol;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MagicEF.Protocol.Tests;

public sealed class RepositoryBaseTests
{
    [Fact]
    public async Task ScopedRepositoriesAndDataSessionShareOneContextAndOneSaveBoundary()
    {
        await using var connection = await OpenConnectionAsync();
        await using var provider = CreateProvider(connection);
        await using var scope = provider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TestContext>();
        await context.Database.EnsureCreatedAsync();
        var widgetRepository = scope.ServiceProvider.GetRequiredService<IWidgetRepository>();
        var auditRepository = scope.ServiceProvider.GetRequiredService<IAuditRepository>();
        var dataSession = scope.ServiceProvider.GetRequiredService<IDataSession<TestContext>>();
        var widget = new Widget { Name = "one" };
        var audit = new AuditEntry { Widget = widget, Message = "created" };

        widgetRepository.Add(widget);
        auditRepository.Add(audit);

        Assert.Same(widgetRepository.Context, auditRepository.Context);
        Assert.Same(context, widgetRepository.Context);
        Assert.Equal(EntityState.Added, context.Entry(widget).State);
        Assert.Equal(EntityState.Added, context.Entry(audit).State);
        Assert.Equal(0, await context.Widgets.CountAsync());
        Assert.Equal(0, await context.AuditEntries.CountAsync());

        Assert.Equal(2, await dataSession.SaveChangesAsync());

        Assert.Equal(1, context.SaveChangesAsyncCalls);
        Assert.Equal(1, await context.Widgets.CountAsync());
        Assert.Equal(1, await context.AuditEntries.CountAsync());
    }

    [Fact]
    public async Task CrudAndRangeMethodsOnlyChangeTrackingState()
    {
        await using var connection = await OpenConnectionAsync();
        var options = CreateOptions(connection);
        await using var context = new TestContext(options);
        await context.Database.EnsureCreatedAsync();
        var repository = new RepositoryBase<Widget>(context);
        var first = new Widget { Name = "first" };
        var second = new Widget { Name = "second" };

        await repository.AddAsync(first);
        await repository.AddRangeAsync([second]);

        Assert.Equal(EntityState.Added, context.Entry(first).State);
        Assert.Equal(EntityState.Added, context.Entry(second).State);
        Assert.Equal(0, await context.Widgets.CountAsync());

        await context.SaveChangesAsync();
        first.Name = "updated";
        repository.Update(first);
        repository.UpdateRange([second]);

        Assert.Equal(EntityState.Modified, context.Entry(first).State);
        Assert.Equal(EntityState.Modified, context.Entry(second).State);

        repository.Delete(first);
        repository.DeleteRange([second]);

        Assert.Equal(EntityState.Deleted, context.Entry(first).State);
        Assert.Equal(EntityState.Deleted, context.Entry(second).State);
        Assert.Equal(2, await context.Widgets.CountAsync());
    }

    [Fact]
    public async Task FailedRelationalSaveRollsBackChangesFromMultipleRepositories()
    {
        await using var connection = await OpenConnectionAsync();
        await using var provider = CreateProvider(connection);
        await using var scope = provider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TestContext>();
        await context.Database.EnsureCreatedAsync();
        var widgetRepository = scope.ServiceProvider.GetRequiredService<IWidgetRepository>();
        var auditRepository = scope.ServiceProvider.GetRequiredService<IAuditRepository>();
        var dataSession = scope.ServiceProvider.GetRequiredService<IDataSession<TestContext>>();
        var widget = new Widget { Name = "valid" };

        widgetRepository.Add(widget);
        auditRepository.Add(new AuditEntry
        {
            Widget = widget,
            Message = null!
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => dataSession.SaveChangesAsync());

        await using var verification = new TestContext(CreateOptions(connection));
        Assert.Equal(0, await verification.Widgets.CountAsync());
        Assert.Equal(0, await verification.AuditEntries.CountAsync());
    }

    [Fact]
    public async Task CancelledSessionSaveDoesNotPersistAndLeavesChangeTracked()
    {
        await using var connection = await OpenConnectionAsync();
        await using var provider = CreateProvider(connection);
        await using var scope = provider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TestContext>();
        await context.Database.EnsureCreatedAsync();
        var repository = scope.ServiceProvider.GetRequiredService<IWidgetRepository>();
        var dataSession = scope.ServiceProvider.GetRequiredService<IDataSession<TestContext>>();
        var widget = new Widget { Name = "cancelled" };
        repository.Add(widget);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => dataSession.SaveChangesAsync(cancellation.Token));

        Assert.Equal(EntityState.Added, context.Entry(widget).State);
        await using var verification = new TestContext(CreateOptions(connection));
        Assert.Equal(0, await verification.Widgets.CountAsync());
    }

    [Fact]
    public async Task DataSessionSupportsAnExplicitSynchronousSaveBoundary()
    {
        await using var connection = await OpenConnectionAsync();
        await using var provider = CreateProvider(connection);
        await using var scope = provider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TestContext>();
        await context.Database.EnsureCreatedAsync();
        var repository = scope.ServiceProvider.GetRequiredService<IWidgetRepository>();
        var dataSession = scope.ServiceProvider.GetRequiredService<IDataSession<TestContext>>();
        repository.Add(new Widget { Name = "sync" });

        Assert.Equal(1, dataSession.SaveChanges());

        Assert.Equal(1, context.SaveChangesCalls);
        Assert.Equal(1, await context.Widgets.CountAsync());
    }

    [Fact]
    public void RepositoryContractDoesNotExposeFakeAsyncMutations()
    {
        var methodNames = typeof(IRepository<Widget>)
            .GetMethods()
            .Select(static method => method.Name)
            .ToArray();

        Assert.Contains(nameof(IRepository<Widget>.AddAsync), methodNames);
        Assert.Contains(nameof(IRepository<Widget>.AddRangeAsync), methodNames);
        Assert.DoesNotContain("UpdateAsync", methodNames);
        Assert.DoesNotContain("UpdateRangeAsync", methodNames);
        Assert.DoesNotContain("DeleteAsync", methodNames);
        Assert.DoesNotContain("DeleteRangeAsync", methodNames);
    }

    private static ServiceProvider CreateProvider(SqliteConnection connection)
    {
        var services = new ServiceCollection();
        services.AddSingleton(connection);
        services.AddDbContext<TestContext>((provider, options) =>
            options.UseSqlite(provider.GetRequiredService<SqliteConnection>()));
        services.AddMagicEfDataSession<TestContext>();
        services.AddMagicEfRepository<IWidgetRepository, WidgetRepository>();
        services.AddMagicEfRepository<IAuditRepository, AuditRepository>();
        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });
    }

    private static async Task<SqliteConnection> OpenConnectionAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        return connection;
    }

    private static DbContextOptions<TestContext> CreateOptions(SqliteConnection connection)
        => new DbContextOptionsBuilder<TestContext>()
            .UseSqlite(connection)
            .Options;

    private interface IWidgetRepository : IRepository<Widget>
    {
        TestContext Context { get; }
    }

    private interface IAuditRepository : IRepository<AuditEntry>
    {
        TestContext Context { get; }
    }

    private sealed class WidgetRepository(TestContext context)
        : RepositoryBase<Widget>(context), IWidgetRepository
    {
        public TestContext Context => (TestContext)DbContext;
    }

    private sealed class AuditRepository(TestContext context)
        : RepositoryBase<AuditEntry>(context), IAuditRepository
    {
        public TestContext Context => (TestContext)DbContext;
    }

    private sealed class TestContext(DbContextOptions<TestContext> options) : DbContext(options)
    {
        public int SaveChangesCalls { get; private set; }

        public int SaveChangesAsyncCalls { get; private set; }

        public DbSet<Widget> Widgets => Set<Widget>();

        public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

        public override int SaveChanges()
        {
            SaveChangesCalls++;
            return base.SaveChanges();
        }

        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesAsyncCalls++;
            return base.SaveChangesAsync(cancellationToken);
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Widget>()
                .Property(widget => widget.Name)
                .IsRequired();
            modelBuilder.Entity<AuditEntry>()
                .Property(audit => audit.Message)
                .IsRequired();
            modelBuilder.Entity<AuditEntry>()
                .HasOne(audit => audit.Widget)
                .WithMany(widget => widget.AuditEntries)
                .HasForeignKey(audit => audit.WidgetId)
                .IsRequired();
        }
    }

    private sealed class Widget
    {
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public ICollection<AuditEntry> AuditEntries { get; } = [];
    }

    private sealed class AuditEntry
    {
        public int Id { get; set; }

        public int WidgetId { get; set; }

        public Widget Widget { get; set; } = null!;

        public string Message { get; set; } = string.Empty;
    }
}
