# MagicEF

MagicEF is an EF-aware architecture protocol compiler. It reads an existing Entity Framework Core model, creates the repetitive repository architecture once, and verifies that the application keeps following that protocol.

> Scaffold once; validate forever. Repository interfaces, concrete repositories, extension partials, and metadata files become developer-owned the moment MagicEF creates them. `sync` never overwrites them.

MagicEF is not an ORM, a migration runner, a database deployment tool, or an automatic DTO/controller generator. EF Core remains responsible for persistence and migrations.

## Install

Pin the tool in a repository-local manifest:

```bash
dotnet new tool-manifest
dotnet tool install MagicEF.Cli
dotnet tool restore
```

Add the reference protocol and analyzer to the EF project when using MagicEF's defaults:

```bash
dotnet add package MagicEF.Protocol
dotnet add package MagicEF.Analyzers
```

## First use

Given a normal EF Core project with a design-time context factory:

```bash
magicef init --project src/MyApp.Data/MyApp.Data.csproj --context MyAppDbContext
magicef sync --dry-run
magicef sync --apply-safe-fixes
magicef validate
```

For an entity `Widget`, the default protocol creates:

```text
Repositories/Interfaces/IWidgetRepository.cs
Repositories/WidgetRepository.cs
Extensions/Widget.Extensions.cs
Metadata/WidgetMetadata.cs
MagicEF.Generated/RepositoryRegistration.g.cs
```

Primary keys come from the actual EF model, including Fluent API and composite keys. Generated lookup methods are strongly typed—there is no `object` or dictionary key bridge.

```csharp
public Task<List<Widget>> GetActiveWidgetsAsync(
    long companyId,
    CancellationToken cancellationToken = default)
    => GetAllNoTracking()
        .Where(widget => widget.CompanyId == companyId && widget.IsActive)
        .ToListAsync(cancellationToken);
```

Custom database LINQ belongs in the concrete repository, which MagicEF never regenerates.

Write methods stage changes in the scoped EF change tracker. Commit the application operation explicitly through the context-specific data session so multiple repositories participate in one save boundary:

```csharp
clientRepository.Add(client);
auditRepository.Add(auditEntry);
serviceRepository.Update(service);

await dataSession.SaveChangesAsync(cancellationToken);
```

The generated DI registry registers `IDataSession<TContext>` against the same scoped context used by generated repositories. Persistence, constraint, and optimistic-concurrency exceptions are therefore raised by `SaveChanges`/`SaveChangesAsync`, not by the staging calls.

## Commands

- `magicef init` creates `magicef.json` and protocol directories for an existing EF project.
- `magicef sync` creates missing developer-owned artifacts and updates only marked `.g.cs` files.
- `magicef validate` performs read-only, CI-friendly conformance checks.
- `magicef doctor` diagnoses SDK, project, Roslyn, context factory, model, and output-path problems.

`sync`, `validate`, and `doctor` support `--format json` for agents and CI. See the [getting-started guide](docs/getting-started.md), [protocol](docs/protocol.md), [CLI reference](docs/cli-reference.md), [configuration](docs/configuration.md), [safety guarantees](docs/safety.md), and [analyzer catalog](docs/analyzers.md).

## Database migrations

Migrations are intentionally outside MagicEF. Use EF Core normally (`dotnet ef migrations ...`) or your chosen database deployment system.

## Build from source

```bash
dotnet restore MagicEF.slnx
dotnet build MagicEF.slnx --configuration Release
dotnet test MagicEF.slnx --configuration Release --no-build
```

MagicEF targets .NET 10 LTS and is licensed under Apache-2.0.
