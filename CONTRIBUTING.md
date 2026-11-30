# Contributing to MagicEF

## Setup

Install the .NET 10 SDK, clone the repository, and run:

```bash
dotnet restore MagicEF.slnx
dotnet build MagicEF.slnx --configuration Release
dotnet test MagicEF.slnx --configuration Release --no-build
```

The solution contains Core, CLI, Protocol, Analyzer, unit-test, analyzer-test, and real temporary-project integration-test projects. Keep workspace/process/filesystem boundaries behind small interfaces or services so focused unit tests remain possible.

## .NET 11 development profile

The standard profile targets .NET 10. To qualify a local MagicEF CLI
against a .NET 11 and EF Core 11 project, run with a .NET 11-only SDK
installation and select the development target for the complete build:

```bash
export MagicEfTargetFramework=net11.0
dotnet --version
dotnet test tests/MagicEF.IntegrationTests -c Release
```

The integration fixture uses the matching EF and SQLite packages and
runs the actual CLI against a temporary project. Keep these artifacts
local unless publication of this target is separately reviewed.

## Changes to protocol output

Generated C# must be deterministic, parse successfully through Roslyn before writing, and preserve the developer/generated ownership distinction. Update renderer tests and end-to-end expectations for intentional output changes. Never add an overwrite path for a developer-owned artifact.

## Diagnostics

Add analyzer descriptors to `MagicEfDiagnostics`, implementation coverage, exact positive/negative tests, `AnalyzerReleases.Unshipped.md`, and `docs/analyzers.md`. Heavy EF runtime facts belong in CLI validation rather than the edit-time analyzer.

## Pull requests

Use feature branches from `main`. Include focused tests and documentation. `release` is publication-only and should receive reviewed pull requests. Do not commit build output or packages.

## Packages and releases

The public packages are `MagicEF.Cli`, `MagicEF.Protocol`, and `MagicEF.Analyzers`. Validate local packages with:

```bash
dotnet pack src/MagicEF.Cli/MagicEF.Cli.csproj --configuration Release --output artifacts/nuget
dotnet pack src/MagicEF.Protocol/MagicEF.Protocol.csproj --configuration Release --output artifacts/nuget
dotnet pack src/MagicEF.Analyzers/MagicEF.Analyzers.csproj --configuration Release --output artifacts/nuget
pwsh ./eng/ValidatePackages.ps1 -Directory artifacts/nuget -Version 0.1.0
```

Do not publish manually from `main`. The trusted `publish-nuget.yml` workflow on `release` owns versioning, package validation, OIDC login, publication, tagging, and GitHub Release creation.

