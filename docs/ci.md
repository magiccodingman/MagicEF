# Continuous integration and releases

## Consumer validation

Pin the tool with `.config/dotnet-tools.json`, then validate after build:

```yaml
- uses: actions/setup-dotnet@v4
  with:
    dotnet-version: 10.0.x
- run: dotnet tool restore
- run: dotnet build MyApp.slnx --configuration Release
- run: dotnet magicef validate --format json
```

Do not run `sync` as an automatic CI repair step. Missing protocol changes should be reviewed and committed.

## This repository

`.github/workflows/ci.yml` runs restore, warnings-as-errors build, all tests (including analyzer and temporary-project end-to-end tests), and package validation across Ubuntu, Windows, and macOS. A separate smoke job installs the actual locally packed `MagicEF.Cli` `.nupkg` into a temporary tool manifest and invokes `--version` and `--help`.

## NuGet Trusted Publishing

Publication occurs only from the long-lived `release` branch through `.github/workflows/publish-nuget.yml`. Configure the NuGet.org Trusted Publishing policy exactly as follows:

| Field | Value |
|---|---|
| Repository owner | `magiccodingman` |
| Repository | `MagicEF` |
| Workflow | `publish-nuget.yml` |
| Environment | `release` |

Create the protected GitHub environment `release`, protect the `release` branch, and add the repository secret `NUGET_USER` containing the NuGet.org profile/username (not an email address). The publish job grants `contents: write` and `id-token: write`; `NuGet/login@v1` exchanges OIDC for a temporary API key. No long-lived NuGet API key is stored.

The workflow detects package-affecting changes, resolves a version against Git/NuGet history, validates package ID/version/license/repository/readme/icon, publishes, tags, and creates a GitHub Release.

