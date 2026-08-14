# Getting started

## 1. Prepare an EF Core project

MagicEF operates on a model you already own. Create entities and configure EF normally. The CLI needs to instantiate the context without opening a database connection, so a design-time factory is the most deterministic setup:

```csharp
public sealed class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite("Data Source=design-time.db")
            .Options;
        return new AppDbContext(options);
    }
}
```

MagicEF reads `context.Model`; the provider should not connect merely to construct the model.

## 2. Install and configure

```bash
dotnet new tool-manifest
dotnet tool install MagicEF.Cli
dotnet add src/MyApp.Data package MagicEF.Protocol
dotnet add src/MyApp.Data package MagicEF.Analyzers
magicef init --project src/MyApp.Data/MyApp.Data.csproj --context AppDbContext
```

Review `magicef.json`. Paths are relative to the EF project's directory.

## 3. Add an entity

```csharp
public partial class Widget
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
}
```

Configure it with conventions, attributes, or Fluent API. MagicEF uses the runtime EF model for keys, owned/keyless status, and exclusions—not source-text guesses.

## 4. Plan and synchronize

```bash
magicef sync --dry-run
magicef sync --apply-safe-fixes
```

The first command reports exactly what would be created. The second permits the narrow Roslyn edit that adds `partial` when extension scaffolding is enabled. All new repository/interface/extension/metadata files immediately become yours.

## 5. Use the repository

Register the generated registry:

```csharp
services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(connectionString));
services.AddMagicEfRepositories();
```

The context must be scoped (the `AddDbContext` default). The generated registry registers repositories and `IDataSession<AppDbContext>` in that same scope.

Inject the repository and data session into an application service. Repository write methods stage changes; the session explicitly saves the complete application operation:

```csharp
public sealed class WidgetService(
    IWidgetRepository widgets,
    IDataSession<AppDbContext> dataSession)
{
    public async Task CreateAsync(Widget widget, CancellationToken cancellationToken)
    {
        widgets.Add(widget);
        await dataSession.SaveChangesAsync(cancellationToken);
    }
}
```

Persistence exceptions occur at `SaveChangesAsync`, after EF validates and sends all pending changes. Add custom query methods to `WidgetRepository`; repeated synchronization leaves that file byte-for-byte unchanged.

## 6. Validate continuously

```bash
magicef validate
magicef validate --format json
```

Add validation to CI and keep `MagicEF.Analyzers` referenced so drift appears during normal builds. EF migrations remain a separate workflow.
