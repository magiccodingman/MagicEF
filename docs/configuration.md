# Configuration

`magicef.json` schema version 1 describes protocol intent. Paths must be relative, non-empty, and cannot traverse outside the target project.

```json
{
  "$schema": "https://raw.githubusercontent.com/magiccodingman/MagicEF/main/schemas/magicef.schema.json",
  "schemaVersion": 1,
  "project": "MyApp.Data.csproj",
  "context": "MyApp.Data.AppDbContext",
  "entities": {
    "namespace": "MyApp.Data.Entities",
    "path": "Entities",
    "excluded": ["AuditProjection"],
    "readOnly": ["SearchProjection"]
  },
  "protocol": {
    "repositoryInterface": {
      "enabled": true,
      "path": "Repositories/Interfaces",
      "namespace": "MyApp.Data.Repositories.Interfaces"
    },
    "repository": {
      "enabled": true,
      "path": "Repositories",
      "namespace": "MyApp.Data.Repositories",
      "baseType": "MagicEF.Protocol.RepositoryBase<{Entity}>"
    },
    "extensions": {
      "enabled": true,
      "path": "Extensions",
      "namespace": "MyApp.Data.Entities"
    },
    "metadata": {
      "enabled": true,
      "path": "Metadata",
      "namespace": "MyApp.Data.Metadata"
    },
    "stronglyTypedGetById": true,
    "generatedRegistration": true
  },
  "enforcement": {
    "directDbContextAccess": {
      "enabled": true,
      "severity": "error",
      "allowedNamespaces": [
        "MyApp.Data.Repositories",
        "MyApp.Data.Infrastructure"
      ]
    }
  },
  "generation": {
    "generatedPath": "MagicEF.Generated"
  }
}
```

`project` is relative to the configuration file. Artifact paths and `generation.generatedPath` are relative to the project. Namespace fields determine expected symbol names; extension partials always use the actual entity namespace so they remain the same CLR type.

`repository.baseType` must contain `{Entity}` and can name an application-specific generic base. Disable any artifact with its `enabled` flag. `stronglyTypedGetById` controls key members, while `generatedRegistration` controls the owned DI registry.

The checked-in [JSON Schema](../schemas/magicef.schema.json) enables IDE completion.

