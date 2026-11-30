using System.Reflection;
using System.Runtime.Loader;
using System.Runtime.Versioning;
using MagicEF.Core.Configuration;
using MagicEF.Core.Workspaces;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Metadata;

namespace MagicEF.Core.Metadata;

public sealed class ModelLoadException(string message, Exception? innerException = null)
    : Exception(message, innerException);

public sealed class EfCoreModelProvider
{
    private readonly BuildCoordinator _buildCoordinator;
    private readonly RoslynWorkspaceLoader _workspaceLoader;

    public EfCoreModelProvider(
        BuildCoordinator? buildCoordinator = null,
        RoslynWorkspaceLoader? workspaceLoader = null)
    {
        _buildCoordinator = buildCoordinator ?? new BuildCoordinator();
        _workspaceLoader = workspaceLoader ?? new RoslynWorkspaceLoader();
    }

    public async Task<ModelSnapshot> InspectAsync(
        LoadedConfiguration configuration,
        bool build = true,
        CancellationToken cancellationToken = default)
    {
        if (build)
        {
            var result = await _buildCoordinator.BuildAsync(
                configuration.ProjectPath, cancellationToken).ConfigureAwait(false);
            if (result.ExitCode != 0)
            {
                throw new ModelLoadException(
                    "The target project did not build successfully.\n" + result.StandardOutput + result.StandardError);
            }
        }

        using var workspaceProject = await _workspaceLoader.LoadAsync(
            configuration.ProjectPath, cancellationToken).ConfigureAwait(false);
        var candidates = FindContextCandidates(workspaceProject.Compilation);
        var selected = SelectContext(candidates, configuration.Value.Context);
        var outputPath = ResolveOutputAssemblyPath(
            workspaceProject.Project.OutputFilePath,
            configuration.ProjectDirectory,
            workspaceProject.Project.AssemblyName);
        if (string.IsNullOrWhiteSpace(outputPath) || !File.Exists(outputPath))
        {
            throw new ModelLoadException(
                $"The compiled target assembly could not be found. Build the project and run again. Expected: {outputPath ?? "<unknown>"}");
        }

        var sourceTypes = await ReadSourceTypesAsync(workspaceProject.Project, cancellationToken).ConfigureAwait(false);
        var loadContext = new TargetProjectLoadContext(outputPath);
        try
        {
            var assembly = loadContext.LoadFromAssemblyPath(outputPath);
            var contextType = GetLoadableTypes(assembly).SingleOrDefault(type =>
                string.Equals(type.FullName, selected, StringComparison.Ordinal))
                ?? throw new ModelLoadException($"Configured DbContext '{selected}' was not found in {outputPath}.");
            using var context = CreateContext(assembly, contextType);
            var entities = context.Model.GetEntityTypes()
                .Select(entityType => CreateDescriptor(entityType, sourceTypes, configuration.Value))
                .Where(static entity => entity is not null)
                .Cast<EntityDescriptor>()
                .OrderBy(static entity => entity.ClrTypeName, StringComparer.Ordinal)
                .ToArray();

            return new ModelSnapshot(
                configuration.ProjectPath,
                assembly.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName ?? "unknown",
                contextType.FullName!,
                candidates,
                entities,
                workspaceProject.Diagnostics,
                outputPath,
                typeof(DbContext).Assembly.GetName().Version?.ToString());
        }
        catch (ModelLoadException)
        {
            throw;
        }
        catch (Exception exception)
        {
            throw new ModelLoadException(
                $"Unable to load the EF model for '{selected}'. Provide a public IDesignTimeDbContextFactory<{contextTypeName(selected)}> that creates the context without connecting to the database. {exception.GetBaseException().Message}",
                exception);
        }
        finally
        {
            loadContext.Unload();
        }
    }

    public async Task<IReadOnlyList<string>> DiscoverContextsAsync(
        string projectPath,
        CancellationToken cancellationToken = default)
    {
        using var workspace = await _workspaceLoader.LoadAsync(projectPath, cancellationToken).ConfigureAwait(false);
        return FindContextCandidates(workspace.Compilation);
    }

    private static string contextTypeName(string name)
        => name[(name.LastIndexOf('.') + 1)..];

    private static string? ResolveOutputAssemblyPath(
        string? workspaceOutputPath,
        string projectDirectory,
        string? assemblyName)
    {
        if (!string.IsNullOrWhiteSpace(workspaceOutputPath)
            && File.Exists(workspaceOutputPath)
            && File.Exists(Path.ChangeExtension(workspaceOutputPath, ".deps.json")))
        {
            return workspaceOutputPath;
        }

        if (string.IsNullOrWhiteSpace(assemblyName))
        {
            return workspaceOutputPath;
        }

        var binDirectory = Path.Combine(projectDirectory, "bin");
        if (!Directory.Exists(binDirectory))
        {
            return workspaceOutputPath;
        }

        return Directory.GetFiles(binDirectory, assemblyName + ".dll", SearchOption.AllDirectories)
            .Where(path => File.Exists(Path.ChangeExtension(path, ".deps.json")))
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault() ?? workspaceOutputPath;
    }

    private static IReadOnlyList<string> FindContextCandidates(Compilation compilation)
    {
        var result = new List<string>();
        Visit(compilation.Assembly.GlobalNamespace, result);
        return result.Order(StringComparer.Ordinal).ToArray();

        static void Visit(INamespaceSymbol namespaceSymbol, List<string> result)
        {
            foreach (var type in namespaceSymbol.GetTypeMembers())
            {
                if (InheritsFrom(type, "Microsoft.EntityFrameworkCore.DbContext"))
                {
                    result.Add(type.ToDisplayString());
                }
            }

            foreach (var child in namespaceSymbol.GetNamespaceMembers())
            {
                Visit(child, result);
            }
        }
    }

    private static bool InheritsFrom(INamedTypeSymbol type, string metadataName)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (current.ToDisplayString() == metadataName)
            {
                return true;
            }
        }

        return false;
    }

    private static string SelectContext(IReadOnlyList<string> candidates, string configured)
    {
        var matches = candidates.Where(candidate =>
            string.Equals(candidate, configured, StringComparison.Ordinal)
            || string.Equals(contextTypeName(candidate), configured, StringComparison.Ordinal)).ToArray();
        return matches.Length switch
        {
            1 => matches[0],
            0 => throw new ModelLoadException(
                $"DbContext '{configured}' was not found. Candidates: {string.Join(", ", candidates)}"),
            _ => throw new ModelLoadException(
                $"DbContext name '{configured}' is ambiguous. Use a fully qualified name: {string.Join(", ", matches)}")
        };
    }

    private static DbContext CreateContext(Assembly assembly, Type contextType)
    {
        foreach (var factoryType in GetLoadableTypes(assembly).Where(static type => !type.IsAbstract))
        {
            var factoryInterface = factoryType.GetInterfaces().FirstOrDefault(@interface =>
                @interface.IsGenericType
                && @interface.GetGenericTypeDefinition() == typeof(IDesignTimeDbContextFactory<>)
                && @interface.GenericTypeArguments[0] == contextType);
            if (factoryInterface is null)
            {
                continue;
            }

            var factory = Activator.CreateInstance(factoryType, nonPublic: true)
                ?? throw new ModelLoadException($"Could not create design-time factory '{factoryType.FullName}'.");
            var method = factoryInterface.GetMethod(nameof(IDesignTimeDbContextFactory<DbContext>.CreateDbContext))!;
            return (DbContext)(method.Invoke(factory, [Array.Empty<string>()])
                ?? throw new ModelLoadException($"Design-time factory '{factoryType.FullName}' returned null."));
        }

        var constructor = contextType.GetConstructor(Type.EmptyTypes);
        if (constructor is not null)
        {
            return (DbContext)constructor.Invoke(null);
        }

        throw new ModelLoadException(
            $"No design-time factory or public parameterless constructor can create '{contextType.FullName}'. Add IDesignTimeDbContextFactory<{contextType.Name}>.");
    }

    private static EntityDescriptor? CreateDescriptor(
        IEntityType entityType,
        IReadOnlyDictionary<string, SourceTypeInfo> sourceTypes,
        MagicEfConfiguration configuration)
    {
        var clrType = entityType.ClrType;
        var fullName = clrType.FullName?.Replace('+', '.');
        if (fullName is null)
        {
            return null;
        }

        var ignored = configuration.Entities.Excluded.Any(name => Matches(name, clrType))
            || clrType.GetCustomAttributes().Any(attribute =>
                attribute.GetType().FullName == "MagicEF.Protocol.MagicEfIgnoreAttribute");
        if (ignored)
        {
            return null;
        }

        var implicitJoin = clrType == typeof(Dictionary<string, object>);
        var owned = entityType.FindOwnership() is not null;
        var primaryKey = entityType.FindPrimaryKey();
        var source = sourceTypes.GetValueOrDefault(fullName);
        var readOnly = configuration.Entities.ReadOnly.Any(name => Matches(name, clrType))
            || clrType.GetCustomAttributes().Any(attribute =>
                attribute.GetType().FullName == "MagicEF.Protocol.MagicEfReadOnlyAttribute");

        return new EntityDescriptor(
            fullName,
            clrType.Name,
            clrType.Namespace ?? string.Empty,
            source?.Path,
            source?.IsPartial ?? false,
            owned,
            primaryKey is null,
            implicitJoin,
            primaryKey is null ? null : new PrimaryKeyDescriptor(primaryKey.Properties
                .Select(property => new PropertyDescriptor(
                    property.Name,
                    FormatClrType(property.ClrType),
                    property.IsNullable,
                    property.IsShadowProperty()))
                .ToArray()),
            entityType.GetProperties().Select(property => new PropertyDescriptor(
                property.Name,
                FormatClrType(property.ClrType),
                property.IsNullable,
                property.IsShadowProperty())).ToArray(),
            entityType.GetNavigations().Select(static navigation => navigation.Name).ToArray(),
            entityType.FindAnnotation("Relational:TableName")?.Value as string,
            entityType.FindAnnotation("Relational:Schema")?.Value as string,
            readOnly);
    }

    private static bool Matches(string configuredName, Type type)
        => string.Equals(configuredName, type.Name, StringComparison.Ordinal)
            || string.Equals(configuredName, type.FullName, StringComparison.Ordinal);

    internal static string FormatClrType(Type type)
    {
        var nullable = Nullable.GetUnderlyingType(type);
        var actual = nullable ?? type;
        var name = actual == typeof(bool) ? "bool"
            : actual == typeof(byte) ? "byte"
            : actual == typeof(short) ? "short"
            : actual == typeof(int) ? "int"
            : actual == typeof(long) ? "long"
            : actual == typeof(float) ? "float"
            : actual == typeof(double) ? "double"
            : actual == typeof(decimal) ? "decimal"
            : actual == typeof(char) ? "char"
            : actual == typeof(string) ? "string"
            : actual == typeof(Guid) ? "System.Guid"
            : actual == typeof(DateTime) ? "System.DateTime"
            : actual == typeof(DateOnly) ? "System.DateOnly"
            : actual == typeof(TimeOnly) ? "System.TimeOnly"
            : actual.FullName?.Replace('+', '.') ?? actual.Name;
        return nullable is null ? name : name + "?";
    }

    private static Type[] GetLoadableTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException exception)
        {
            return exception.Types.Where(static type => type is not null).Cast<Type>().ToArray();
        }
    }

    private static async Task<IReadOnlyDictionary<string, SourceTypeInfo>> ReadSourceTypesAsync(
        Project project,
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<string, SourceTypeInfo>(StringComparer.Ordinal);
        foreach (var document in project.Documents)
        {
            var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
            var model = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
            if (root is null || model is null)
            {
                continue;
            }

            foreach (var declaration in root.DescendantNodes().OfType<ClassDeclarationSyntax>())
            {
                if (model.GetDeclaredSymbol(declaration, cancellationToken) is not INamedTypeSymbol symbol)
                {
                    continue;
                }

                var fullName = symbol.ToDisplayString();
                result[fullName] = new SourceTypeInfo(
                    declaration.SyntaxTree.FilePath,
                    declaration.Modifiers.Any(static modifier => modifier.Text == "partial"));
            }
        }

        return result;
    }

    private sealed record SourceTypeInfo(string Path, bool IsPartial);

    private sealed class TargetProjectLoadContext(string assemblyPath) : AssemblyLoadContext(true)
    {
        private readonly AssemblyDependencyResolver _resolver = new(assemblyPath);
        private readonly string _assemblyDirectory = Path.GetDirectoryName(assemblyPath)!;

        protected override IntPtr LoadUnmanagedDll(string unmanagedDllName)
        {
            var path = _resolver.ResolveUnmanagedDllToPath(unmanagedDllName);
            return path is null ? IntPtr.Zero : LoadUnmanagedDllFromPath(path);
        }

        protected override Assembly? Load(AssemblyName assemblyName)
        {
            var shared = Default.Assemblies.FirstOrDefault(assembly =>
                AssemblyName.ReferenceMatchesDefinition(assembly.GetName(), assemblyName));
            if (shared is not null)
            {
                return shared;
            }

            var path = _resolver.ResolveAssemblyToPath(assemblyName);
            if (path is null && assemblyName.Name is not null)
            {
                var adjacent = Path.Combine(_assemblyDirectory, assemblyName.Name + ".dll");
                if (File.Exists(adjacent))
                {
                    path = adjacent;
                }
            }

            return path is null ? null : LoadFromAssemblyPath(path);
        }
    }
}
