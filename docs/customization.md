# Customization

## Custom repository base

Set `protocol.repository.baseType` to a generic application type containing `{Entity}`:

```json
"baseType": "MyApp.Data.ReadReplicaRepositoryBase<{Entity}>"
```

This is the right extension point for read replicas, specialized transactions, tenant filters, or other application behavior. Keep such policy out of MagicEF's universal runtime base.

## Disable components

Set `enabled: false` on repository interface, repository, extensions, or metadata. Set `generatedRegistration: false` when the application owns DI registration. Disabling extensions removes the partial requirement.

## Entity exceptions

- Add a CLR type name to `entities.excluded` or apply `[MagicEfIgnore]` to exclude it.
- Add a keyless CLR type to `entities.readOnly` or apply `[MagicEfReadOnly]` to generate read-only repository abstractions.
- Owned entity types and implicit many-to-many join dictionaries are excluded automatically.

Attributes express exceptions only; the default protocol does not require attribute soup.

## Paths and namespaces

Each component has an independent relative path and namespace. Paths cannot escape the project. Extension declarations stay in the entity's actual namespace regardless of folder placement.

## Direct context access

Keep the strict default and list intentional escape hatches under `enforcement.directDbContextAccess.allowedNamespaces`. Mirror those namespaces to the analyzer build option described in [analyzers](analyzers.md).

