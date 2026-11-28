using System.Reflection;
using System.Text.Json;
using MagicEF.Core.Configuration;
using MagicEF.Core.ClientPersistence;
using MagicEF.Core.Diagnostics;
using MagicEF.Core.Execution;
using MagicEF.Core.Metadata;
using MagicEF.Core.Workspaces;

namespace MagicEF.Cli;

public static class CliApplication
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    public static async Task<int> RunAsync(
        string[] args,
        TextWriter output,
        TextWriter error,
        string currentDirectory,
        CancellationToken cancellationToken = default)
    {
        if (args.Length == 0 || args[0] is "--help" or "-h" or "help")
        {
            await output.WriteLineAsync(HelpText).ConfigureAwait(false);
            return 0;
        }

        if (args[0] is "--version" or "-v")
        {
            await output.WriteLineAsync(GetVersion()).ConfigureAwait(false);
            return 0;
        }

        var command = args[0].ToLowerInvariant();
        var options = new CommandOptions(args.Skip(1).ToArray());
        if (options.HasFlag("--help") || options.HasFlag("-h"))
        {
            await output.WriteLineAsync(CommandHelp(command)).ConfigureAwait(false);
            return command is "init" or "sync" or "validate" or "doctor" or "client-validate" ? 0 : 2;
        }

        try
        {
            return command switch
            {
                "init" => await RunInitAsync(options, output, currentDirectory, cancellationToken).ConfigureAwait(false),
                "sync" => await RunSyncAsync(options, output, currentDirectory, cancellationToken).ConfigureAwait(false),
                "validate" => await RunValidateAsync(options, output, currentDirectory, cancellationToken).ConfigureAwait(false),
                "client-validate" => await RunClientValidateAsync(options, output, currentDirectory, cancellationToken).ConfigureAwait(false),
                "doctor" => await RunDoctorAsync(options, output, currentDirectory, cancellationToken).ConfigureAwait(false),
                _ => throw new UsageException($"Unknown command '{command}'. Run 'magicef --help'.")
            };
        }
        catch (UsageException exception)
        {
            await error.WriteLineAsync("MagicEF usage error: " + exception.Message).ConfigureAwait(false);
            return 2;
        }
        catch (ConfigurationException exception)
        {
            await error.WriteLineAsync("MGEF9000: " + exception.Message).ConfigureAwait(false);
            return 2;
        }
        catch (ModelLoadException exception)
        {
            await error.WriteLineAsync("MagicEF could not load the target project/model: " + exception.Message).ConfigureAwait(false);
            return 3;
        }
        catch (Exception exception)
        {
            await error.WriteLineAsync("MagicEF internal failure: " + exception).ConfigureAwait(false);
            return 4;
        }
    }

    private static async Task<int> RunClientValidateAsync(
        CommandOptions options, TextWriter output, string currentDirectory, CancellationToken cancellationToken)
    {
        var contract = options.Single("--contract") ?? throw new UsageException("--contract is required.");
        var schema = options.Single("--browser-schema") ?? throw new UsageException("--browser-schema is required.");
        var androidEvidence = options.Many("--android-evidence");
        var format = options.Single("--format") ?? "text";
        if (format is not ("text" or "json")) throw new UsageException("Choose text or json output.");
        options.EnsureConsumed();

        IReadOnlyList<ClientPersistenceDiagnostic> diagnostics;
        try
        {
            await using var contractInput = File.OpenRead(Path.GetFullPath(contract, currentDirectory));
            await using var schemaInput = File.OpenRead(Path.GetFullPath(schema, currentDirectory));
            using var declaration = await JsonDocument.ParseAsync(contractInput, cancellationToken: cancellationToken).ConfigureAwait(false);
            using var export = await JsonDocument.ParseAsync(schemaInput, cancellationToken: cancellationToken).ConfigureAwait(false);
            var observed = new List<JsonElement>(androidEvidence.Count);
            foreach (var path in androidEvidence)
            {
                await using var input = File.OpenRead(Path.GetFullPath(path, currentDirectory));
                using var document = await JsonDocument.ParseAsync(input, cancellationToken: cancellationToken).ConfigureAwait(false);
                observed.Add(document.RootElement.Clone());
            }

            var browser = BrowserPersistenceValidator.Validate(declaration.RootElement, export.RootElement, Path.GetFileNameWithoutExtension(schema));
            diagnostics = observed.Count == 0 ? browser :
                [.. browser, .. AndroidPersistenceValidator.Validate(declaration.RootElement, observed)];
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or KeyNotFoundException
            or InvalidOperationException or FormatException)
        {
            diagnostics = [new("MGEFC001", "", "The client declaration, browser schema, or Android evidence could not be read as a valid export.")];
        }

        if (format == "json")
            await WriteJsonAsync(output, new { schemaVersion = 1, success = diagnostics.Count == 0, diagnostics }).ConfigureAwait(false);
        else if (diagnostics.Count == 0)
            await output.WriteLineAsync("MagicEF protected browser persistence declarations are valid.").ConfigureAwait(false);
        else
            foreach (var diagnostic in diagnostics)
                await output.WriteLineAsync($"{diagnostic.Code} error: {diagnostic.Operation} {diagnostic.Message}").ConfigureAwait(false);

        return diagnostics.Count == 0 ? 0 : 1;
    }

    private static async Task<int> RunInitAsync(
        CommandOptions options,
        TextWriter output,
        string currentDirectory,
        CancellationToken cancellationToken)
    {
        var project = ProjectLocator.Find(options.Single("--project"), currentDirectory);
        var paths = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["entities"] = options.Single("--entities-path"),
            ["repositories"] = options.Single("--repositories-path"),
            ["interfaces"] = options.Single("--interfaces-path"),
            ["extensions"] = options.Single("--extensions-path"),
            ["metadata"] = options.Single("--metadata-path")
        };
        var context = options.Single("--context");
        var config = options.Single("--config");
        var force = options.HasFlag("--force-config");
        _ = options.HasFlag("--non-interactive");
        _ = options.Single("--solution");
        options.EnsureConsumed();
        var result = await new InitEngine().RunAsync(
            project, context, config, force, paths, cancellationToken).ConfigureAwait(false);
        await output.WriteLineAsync($$"""
            MagicEF configuration created.
            Project: {{result.ProjectPath}}
            Context: {{result.Context}}
            Config:  {{result.ConfigPath}}

            Add MagicEF.Protocol and MagicEF.Analyzers to the target project (or configure custom protocol types), then run:
              magicef sync --dry-run
              magicef sync --apply-safe-fixes
            """).ConfigureAwait(false);
        return 0;
    }

    private static async Task<int> RunSyncAsync(
        CommandOptions options,
        TextWriter output,
        string currentDirectory,
        CancellationToken cancellationToken)
    {
        var loaded = LoadConfiguration(options, currentDirectory);
        var dryRun = options.HasFlag("--dry-run");
        var applyFixes = options.HasFlag("--apply-safe-fixes");
        var noBuild = options.HasFlag("--no-build");
        _ = options.HasFlag("--verbose");
        var entities = options.Many("--entity");
        var format = ReadFormat(options);
        loaded = ApplyOverrides(loaded, options.Single("--project"), options.Single("--context"), currentDirectory);
        options.EnsureConsumed();
        var result = await new SyncEngine().RunAsync(
            loaded, dryRun, applyFixes, !noBuild, entities, cancellationToken).ConfigureAwait(false);
        if (format == "json")
        {
            await WriteJsonAsync(output, ToSyncJson(result)).ConfigureAwait(false);
        }
        else
        {
            await WriteSyncTextAsync(output, result, dryRun).ConfigureAwait(false);
        }

        return result.Success ? 0 : 1;
    }

    private static async Task<int> RunValidateAsync(
        CommandOptions options,
        TextWriter output,
        string currentDirectory,
        CancellationToken cancellationToken)
    {
        var loaded = LoadConfiguration(options, currentDirectory);
        var warningsAsErrors = options.HasFlag("--warnings-as-errors");
        _ = options.HasFlag("--verbose");
        var format = ReadFormat(options);
        loaded = ApplyOverrides(loaded, options.Single("--project"), options.Single("--context"), currentDirectory);
        options.EnsureConsumed();
        var result = await new ValidateEngine().RunAsync(
            loaded, warningsAsErrors, build: true, cancellationToken).ConfigureAwait(false);
        if (format == "json")
        {
            await WriteJsonAsync(output, result).ConfigureAwait(false);
        }
        else
        {
            await output.WriteLineAsync(result.Success
                ? $"MagicEF protocol is valid for {result.Context}."
                : $"MagicEF protocol validation failed for {result.Context}.").ConfigureAwait(false);
            await WriteDiagnosticsAsync(output, result.Diagnostics).ConfigureAwait(false);
        }

        return result.Success ? 0 : 1;
    }

    private static async Task<int> RunDoctorAsync(
        CommandOptions options,
        TextWriter output,
        string currentDirectory,
        CancellationToken cancellationToken)
    {
        var loaded = LoadConfiguration(options, currentDirectory);
        var format = ReadFormat(options);
        loaded = ApplyOverrides(loaded, options.Single("--project"), options.Single("--context"), currentDirectory);
        options.EnsureConsumed();
        var report = await new DoctorEngine().RunAsync(loaded, cancellationToken).ConfigureAwait(false);
        if (format == "json")
        {
            await WriteJsonAsync(output, report).ConfigureAwait(false);
        }
        else
        {
            await output.WriteLineAsync($$"""
                MagicEF doctor
                Version:              {{report.MagicEfVersion}}
                .NET SDK:             {{report.DotNetVersion}}
                Config:               {{report.ConfigPath}}
                Project:              {{report.ProjectPath}}
                Target framework:     {{report.TargetFramework ?? "unknown"}}
                EF Core:              {{report.EfCoreVersion ?? "unknown"}}
                Roslyn workspace:     {{(report.WorkspaceLoaded ? "OK" : "FAILED")}}
                Context candidates:   {{string.Join(", ", report.ContextCandidates)}}
                Configured context:   {{report.ConfiguredContext}}
                EF model:             {{(report.ModelLoaded ? "OK" : "FAILED")}}
                Entities:             {{report.EntityCount}}
                """).ConfigureAwait(false);
            foreach (var path in report.WritableOutputDirectories)
            {
                await output.WriteLineAsync($"Output writable:       {(path.Value ? "yes" : "no")} {path.Key}").ConfigureAwait(false);
            }

            await WriteDiagnosticsAsync(output, report.Diagnostics).ConfigureAwait(false);
        }

        return report.Success ? 0 : 3;
    }

    private static LoadedConfiguration LoadConfiguration(CommandOptions options, string currentDirectory)
    {
        var config = options.Single("--config");
        return new ConfigurationLoader().Load(ConfigurationLocator.Find(config, currentDirectory));
    }

    private static LoadedConfiguration ApplyOverrides(
        LoadedConfiguration loaded,
        string? project,
        string? context,
        string currentDirectory)
    {
        if (!string.IsNullOrWhiteSpace(project))
        {
            var projectPath = Path.GetFullPath(project, currentDirectory);
            loaded.Value.Project = Path.GetRelativePath(Path.GetDirectoryName(loaded.ConfigPath)!, projectPath);
            loaded = new LoadedConfiguration(
                loaded.Value,
                loaded.ConfigPath,
                projectPath,
                Path.GetDirectoryName(projectPath)!);
        }

        if (!string.IsNullOrWhiteSpace(context))
        {
            loaded.Value.Context = context;
        }

        return loaded;
    }

    private static string ReadFormat(CommandOptions options)
    {
        var format = options.Single("--format") ?? "text";
        if (format is not ("text" or "json"))
        {
            throw new UsageException("--format must be 'text' or 'json'.");
        }

        return format;
    }

    private static async Task WriteSyncTextAsync(TextWriter output, SyncResult result, bool dryRun)
    {
        await output.WriteLineAsync(dryRun ? "MagicEF sync dry run" : "MagicEF sync").ConfigureAwait(false);
        await output.WriteLineAsync($"Project: {result.Project}").ConfigureAwait(false);
        await output.WriteLineAsync($"Context: {result.Context}").ConfigureAwait(false);
        await output.WriteLineAsync($"Entities discovered: {result.EntitiesDiscovered}").ConfigureAwait(false);
        await WriteArtifactsAsync(output, dryRun ? "Would create" : "Created", result.Plan.Create).ConfigureAwait(false);
        await WriteArtifactsAsync(output, dryRun ? "Would update generated-owned" : "Updated generated-owned", result.Plan.UpdateGenerated).ConfigureAwait(false);
        if (result.Plan.Unchanged.Count > 0)
        {
            await output.WriteLineAsync($"Unchanged/developer-owned: {result.Plan.Unchanged.Count}").ConfigureAwait(false);
        }

        foreach (var fix in result.SafeFixes)
        {
            await output.WriteLineAsync("Safe fix: " + fix).ConfigureAwait(false);
        }

        await WriteDiagnosticsAsync(output, result.Diagnostics).ConfigureAwait(false);
        await output.WriteLineAsync(result.Success
            ? dryRun ? "No files changed." : "Protocol synchronized successfully."
            : "Protocol synchronization requires attention.").ConfigureAwait(false);
    }

    private static async Task WriteArtifactsAsync(
        TextWriter output,
        string heading,
        IReadOnlyList<MagicEF.Core.Protocol.ProtocolArtifact> artifacts)
    {
        if (artifacts.Count == 0)
        {
            return;
        }

        await output.WriteLineAsync(heading + ":").ConfigureAwait(false);
        foreach (var artifact in artifacts)
        {
            await output.WriteLineAsync("  " + artifact.Path).ConfigureAwait(false);
        }
    }

    private static async Task WriteDiagnosticsAsync(
        TextWriter output,
        IReadOnlyList<MagicEfDiagnostic> diagnostics)
    {
        foreach (var diagnostic in diagnostics)
        {
            await output.WriteLineAsync(
                $"{diagnostic.Id} {diagnostic.Severity.ToString().ToLowerInvariant()}: {diagnostic.Message}").ConfigureAwait(false);
        }
    }

    private static object ToSyncJson(SyncResult result) => new
    {
        result.SchemaVersion,
        result.Command,
        result.Success,
        result.Project,
        result.Context,
        result.EntitiesDiscovered,
        create = result.Plan.Create.Select(static artifact => artifact.Path),
        updateGenerated = result.Plan.UpdateGenerated.Select(static artifact => artifact.Path),
        unchanged = result.Plan.Unchanged.Select(static artifact => artifact.Path),
        conflicts = result.Plan.Conflicts.Select(static artifact => artifact.Path),
        result.SafeFixes,
        result.Diagnostics
    };

    private static Task WriteJsonAsync(TextWriter output, object value)
        => output.WriteLineAsync(JsonSerializer.Serialize(value, JsonOptions));

    private static string GetVersion()
        => Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.1.0";

    private static string CommandHelp(string command) => command switch
    {
        "init" => "magicef init --project <path> [--context <name>] [--config <path>] [--force-config] [path overrides]",
        "sync" => "magicef sync [--config <path>] [--entity <name>] [--dry-run] [--apply-safe-fixes] [--format text|json] [--no-build]",
        "validate" => "magicef validate [--config <path>] [--warnings-as-errors] [--format text|json]",
        "client-validate" => "magicef client-validate --contract <path> --browser-schema <path> [--android-evidence <path>] [--format text|json]",
        "doctor" => "magicef doctor [--config <path>] [--format text|json]",
        _ => HelpText
    };

    private const string HelpText = """
        MagicEF — EF-aware repository protocol scaffolding and enforcement

        Usage:
          magicef init       Configure an existing EF Core project
          magicef sync       Create missing protocol files without overwriting developer files
          magicef validate   Verify protocol conformance without changing files
          magicef client-validate  Check client persistence declarations
          magicef doctor     Diagnose project, workspace, context, and model loading
          magicef --version  Print the tool version
          magicef --help     Show this help

        Run 'magicef <command> --help' for command-specific options.
        """;
}

internal sealed class CommandOptions
{
    private readonly string[] _arguments;
    private readonly bool[] _consumed;

    public CommandOptions(string[] arguments)
    {
        _arguments = arguments;
        _consumed = new bool[arguments.Length];
    }

    public bool HasFlag(string name)
    {
        var found = false;
        for (var index = 0; index < _arguments.Length; index++)
        {
            if (!_consumed[index] && _arguments[index] == name)
            {
                _consumed[index] = true;
                found = true;
            }
        }

        return found;
    }

    public string? Single(string name)
    {
        var values = Many(name);
        return values.Count switch
        {
            0 => null,
            1 => values[0],
            _ => throw new UsageException($"Option '{name}' may only be supplied once.")
        };
    }

    public IReadOnlyList<string> Many(string name)
    {
        var values = new List<string>();
        for (var index = 0; index < _arguments.Length; index++)
        {
            if (_consumed[index] || _arguments[index] != name)
            {
                continue;
            }

            if (index + 1 >= _arguments.Length || _arguments[index + 1].StartsWith("-", StringComparison.Ordinal))
            {
                throw new UsageException($"Option '{name}' requires a value.");
            }

            _consumed[index] = true;
            _consumed[index + 1] = true;
            values.Add(_arguments[index + 1]);
            index++;
        }

        return values;
    }

    public void EnsureConsumed()
    {
        var unknown = _arguments.Where((_, index) => !_consumed[index]).ToArray();
        if (unknown.Length > 0)
        {
            throw new UsageException("Unknown or misplaced arguments: " + string.Join(" ", unknown));
        }
    }
}

internal sealed class UsageException(string message) : Exception(message);
