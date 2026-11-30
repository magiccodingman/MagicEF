# CLI reference

## Global options

- `--help`, `-h`: show help.
- `--version`, `-v`: print the installed tool version.

## `magicef init`

Configures an existing EF Core project and creates protocol directories.

- `--project <path>`: target `.csproj`; inferred only when the current directory contains exactly one.
- `--solution <path>`: accepted solution hint for scripted compatibility.
- `--context <name>`: simple or fully qualified `DbContext` name; required when discovery is ambiguous.
- `--config <path>`: output path; defaults to `magicef.json` beside the project.
- `--entities-path`, `--repositories-path`, `--interfaces-path`, `--extensions-path`, `--metadata-path`: relative path overrides.
- `--non-interactive`: never prompts (the v1 CLI is noninteractive by default).
- `--force-config`: replace only the MagicEF configuration.

`init` does not create fake contexts and does not silently add NuGet references.

## `magicef sync`

- `--config <path>`: explicit config; otherwise searches upward.
- `--project <path>`, `--context <name>`: one-run overrides.
- `--entity <name>`: limit scaffolding; repeatable.
- `--dry-run`: plan without writing.
- `--apply-safe-fixes`: allow adding the `partial` modifier.
- `--format text|json`: human or schema-versioned output.
- `--no-build`: use existing build output (advanced).
- `--verbose`: reserved detailed logging switch.

`sync` creates absent developer-owned files and replaces only marked generated-owned files. A second unchanged sync performs no content writes.

## `magicef validate`

Read-only protocol verification. Options: `--project`, `--context`, `--config`, `--format text|json`, `--warnings-as-errors`, and `--verbose`.

## `magicef doctor`

Reports tool/SDK versions, configuration/project paths, target framework, EF Core version, Roslyn status, context candidates, configured context, design-time model status, entity count, and output-path writability. Supports `--project`, `--context`, `--config`, and `--format`.

## Exit codes

| Code | Meaning |
|---:|---|
| 0 | Success / valid protocol |
| 1 | Protocol validation errors |
| 2 | Usage or configuration error |
| 3 | Project build/workspace/model-load failure |
| 4 | Internal MagicEF failure |

JSON documents include `schemaVersion: 1`, command, success, project/context, and structured diagnostics.


## Client persistence validation

```sh
magicef client-validate --contract client-persistence-contracts.json \
  --browser-schema schemas/0002.json --format json
```

This read-only command checks the declared browser schema ID, pinned
revision, authenticated migration capability, store, public field
boundary and required fields. It consumes the export produced by
Magic IndexedDB. It does not create migrations or change the schema.
An invalid declaration or export produces a diagnostic and a nonzero
exit. The caller still owns publication provenance and runtime
encryption and repository qualification.

Add `--android-evidence <path>` to compare a packaged Android model
export in the same invocation. Supply one evidence file per declared
Android operation. The command then checks the repository contract,
physical tables, migration head, and reported encryption provider.
Capture the evidence from the qualification process for the exact APK.
File validation is separate from attestation of its provenance.
