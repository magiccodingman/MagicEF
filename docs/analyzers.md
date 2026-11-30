# Analyzer diagnostics

`MagicEF.Analyzers` keeps protocol drift visible during editing and builds. The CLI remains authoritative for facts that require the runtime EF model, especially Fluent API primary keys, ownership, keyless types, and implicit join entities.

| ID | Default | Meaning |
|---|---|---|
| MGEF0001 | Error | Persistent entity repository is missing |
| MGEF0002 | Error | Repository interface is missing |
| MGEF0003 | Error | Entity is not partial while extensions are enabled |
| MGEF0004 | Error | Extension partial is missing |
| MGEF0005 | Warning | Metadata class is missing |
| MGEF0006 | Error | Repository does not inherit a repository base |
| MGEF0007 | Error | Repository does not implement its interface |
| MGEF0008 | Error (CLI) | Typed key signature differs from EF primary key |
| MGEF0010 | Error (CLI) | Invalid normal protocol for a special EF entity |
| MGEF0102 | Error (CLI) | Existing artifact conflicts; no overwrite occurred |
| MGEF1001 | Error | Direct `DbContext`/`DbSet` entity access bypasses repositories |
| MGEF1002 | Error | Direct `DbContext.SaveChanges*` access bypasses the data session |
| MGEF9000 | Error (CLI) | Configuration cannot be loaded |

## Analyzer configuration

Standard diagnostic severity uses `.editorconfig`:

```ini
dotnet_diagnostic.MGEF1001.severity = warning
```

Analyzer-specific build properties can mirror protocol settings:

```ini
magicef_extensions_enabled = true
magicef_metadata_enabled = true
magicef_direct_dbcontext_access = true
magicef_allowed_namespaces = MyApp.Data.Repositories;MyApp.Data.Infrastructure
```

Expose custom keys to analyzers from a project file when necessary:

```xml
<ItemGroup>
  <CompilerVisibleProperty Include="MagicEfAllowedNamespaces" />
</ItemGroup>
```

Direct access is not reported inside a `DbContext` type. Configure repositories, migrations, test fixtures, bulk operations, custom data sessions, and specialized infrastructure as allowed scopes. `MGEF1002` keeps the explicit save boundary enforceable by directing ordinary application code to `IDataSession<TContext>`. The analyzer deliberately requires semantic proof of a context/`DbSet`; it does not scan text with regular expressions.
