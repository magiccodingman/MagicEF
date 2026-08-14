using System.Diagnostics;
using System.Reflection;
using MagicEF.Core.Configuration;
using MagicEF.Core.Diagnostics;
using MagicEF.Core.Metadata;

namespace MagicEF.Core.Execution;

public sealed class DoctorEngine
{
    private readonly EfCoreModelProvider _modelProvider;

    public DoctorEngine(EfCoreModelProvider? modelProvider = null)
        => _modelProvider = modelProvider ?? new EfCoreModelProvider();

    public async Task<DoctorReport> RunAsync(
        LoadedConfiguration loaded,
        CancellationToken cancellationToken = default)
    {
        var diagnostics = new List<MagicEfDiagnostic>();
        IReadOnlyList<string> candidates = [];
        ModelSnapshot? snapshot = null;
        var workspaceLoaded = false;
        try
        {
            candidates = await _modelProvider.DiscoverContextsAsync(
                loaded.ProjectPath, cancellationToken).ConfigureAwait(false);
            workspaceLoaded = true;
            snapshot = await _modelProvider.InspectAsync(
                loaded, build: true, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            diagnostics.Add(new MagicEfDiagnostic(
                DiagnosticCatalog.ConfigurationFailure,
                MagicEfDiagnosticSeverity.Error,
                exception.GetBaseException().Message));
        }

        var paths = new[]
        {
            loaded.Value.Protocol.RepositoryInterface.Path,
            loaded.Value.Protocol.Repository.Path,
            loaded.Value.Protocol.Extensions.Path,
            loaded.Value.Protocol.Metadata.Path,
            loaded.Value.Generation.GeneratedPath
        };
        var writable = paths.Distinct(StringComparer.Ordinal).ToDictionary(
            path => Path.GetFullPath(path, loaded.ProjectDirectory),
            path => IsWritablePath(Path.GetFullPath(path, loaded.ProjectDirectory)),
            StringComparer.Ordinal);

        return new DoctorReport(
            1,
            "doctor",
            diagnostics.Count == 0,
            Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "unknown",
            await GetDotNetVersionAsync(cancellationToken).ConfigureAwait(false),
            loaded.ConfigPath,
            loaded.ProjectPath,
            snapshot?.TargetFramework,
            snapshot?.EfCoreVersion,
            workspaceLoaded,
            candidates,
            loaded.Value.Context,
            snapshot is not null,
            snapshot?.Entities.Count ?? 0,
            writable,
            diagnostics);
    }

    private static bool IsWritablePath(string path)
    {
        var directory = new DirectoryInfo(path);
        while (!directory.Exists && directory.Parent is not null)
        {
            directory = directory.Parent;
        }

        return directory.Exists && (directory.Attributes & FileAttributes.ReadOnly) == 0;
    }

    private static async Task<string> GetDotNetVersionAsync(CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo("dotnet", "--version")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        using var process = Process.Start(startInfo);
        if (process is null)
        {
            return "unknown";
        }

        var output = await process.StandardOutput.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        return output.Trim();
    }
}

