using Microsoft.Build.Locator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.MSBuild;

namespace MagicEF.Core.Workspaces;

public sealed record WorkspaceProject(
    MSBuildWorkspace Workspace,
    Project Project,
    Compilation Compilation,
    IReadOnlyList<string> Diagnostics) : IDisposable
{
    public void Dispose() => Workspace.Dispose();
}

public sealed class RoslynWorkspaceLoader
{
    private static readonly object RegistrationLock = new();

    public async Task<WorkspaceProject> LoadAsync(
        string projectPath,
        CancellationToken cancellationToken = default)
    {
        EnsureMsBuildRegistered();
        var diagnostics = new List<string>();
        var workspace = MSBuildWorkspace.Create();
        workspace.RegisterWorkspaceFailedHandler(args => diagnostics.Add(args.Diagnostic.Message));
        try
        {
            var project = await workspace.OpenProjectAsync(
                projectPath,
                cancellationToken: cancellationToken).ConfigureAwait(false);
            var compilation = await project.GetCompilationAsync(cancellationToken).ConfigureAwait(false)
                ?? throw new InvalidOperationException($"Roslyn could not compile {projectPath}.");
            return new WorkspaceProject(workspace, project, compilation, diagnostics);
        }
        catch
        {
            workspace.Dispose();
            throw;
        }
    }

    private static void EnsureMsBuildRegistered()
    {
        if (MSBuildLocator.IsRegistered)
        {
            return;
        }

        lock (RegistrationLock)
        {
            if (!MSBuildLocator.IsRegistered)
            {
                MSBuildLocator.RegisterDefaults();
            }
        }
    }
}
