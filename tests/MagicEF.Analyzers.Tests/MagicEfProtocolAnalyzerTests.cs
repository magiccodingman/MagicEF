using System.Collections.Immutable;
using MagicEF.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Microsoft.EntityFrameworkCore;

namespace MagicEF.Analyzers.Tests;

public sealed class MagicEfProtocolAnalyzerTests
{
    [Fact]
    public async Task MissingProtocolProducesActionableDiagnostics()
    {
        const string source = """
            using Microsoft.EntityFrameworkCore;
            namespace Sample;
            public class Widget { public long Id { get; set; } }
            public class AppDbContext : DbContext
            {
                public DbSet<Widget> Widgets => Set<Widget>();
            }
            """;

        var diagnostics = await AnalyzeAsync(source);

        Assert.Contains(diagnostics, diagnostic => diagnostic.Id == "MGEF0001");
        Assert.Contains(diagnostics, diagnostic => diagnostic.Id == "MGEF0002");
        Assert.Contains(diagnostics, diagnostic => diagnostic.Id == "MGEF0003");
    }

    [Fact]
    public async Task DirectDbSetAccessOutsideRepositoryIsReported()
    {
        const string source = """
            using System.Linq;
            using Microsoft.EntityFrameworkCore;
            namespace Sample;
            public partial class Widget { public long Id { get; set; } }
            public partial class Widget { }
            public class WidgetMetadata { }
            public interface IWidgetRepository { }
            public class RepositoryBase<T> { }
            public class WidgetRepository : RepositoryBase<Widget>, IWidgetRepository { }
            public class AppDbContext : DbContext
            {
                public DbSet<Widget> Widgets => Set<Widget>();
            }
            public class Service
            {
                public IQueryable<Widget> Query(AppDbContext context) => context.Widgets.Where(x => x.Id > 0);
            }
            """;

        var diagnostics = await AnalyzeAsync(source);

        Assert.Contains(diagnostics, diagnostic => diagnostic.Id == "MGEF1001");
    }

    [Fact]
    public async Task DirectSaveChangesOutsideInfrastructureIsReported()
    {
        const string source = """
            using System.Threading;
            using System.Threading.Tasks;
            using Microsoft.EntityFrameworkCore;
            namespace Sample;
            public partial class Widget { public long Id { get; set; } }
            public class AppDbContext : DbContext
            {
                public DbSet<Widget> Widgets => Set<Widget>();
            }
            public class Service
            {
                public int Save(AppDbContext context) => context.SaveChanges();
                public Task<int> SaveAsync(AppDbContext context, CancellationToken cancellationToken)
                    => context.SaveChangesAsync(cancellationToken);
            }
            """;

        var diagnostics = await AnalyzeAsync(source);

        Assert.Equal(2, diagnostics.Count(diagnostic => diagnostic.Id == "MGEF1002"));
    }

    [Fact]
    public async Task AllowedNamespaceFromMagicEfConfigurationSuppressesDirectAccess()
    {
        const string source = """
            using System.Linq;
            using Microsoft.EntityFrameworkCore;
            namespace Sample;
            public partial class Widget { public long Id { get; set; } }
            public class AppDbContext : DbContext
            {
                public DbSet<Widget> Widgets => Set<Widget>();
            }
            public class InfrastructureQuery
            {
                public IQueryable<Widget> Query(AppDbContext context) => context.Widgets;
            }
            """;
        const string config = """
            {
              "enforcement": {
                "directDbContextAccess": {
                  "enabled": true,
                  "allowedNamespaces": ["Sample"]
                }
              }
            }
            """;

        var diagnostics = await AnalyzeAsync(source, config);

        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Id == "MGEF1001");
    }

    [Fact]
    public async Task AllowedNamespaceSuppressesDirectSaveChanges()
    {
        const string source = """
            using Microsoft.EntityFrameworkCore;
            namespace Sample.Infrastructure;
            public class AppDbContext : DbContext { }
            public class CustomSession
            {
                public int Save(AppDbContext context) => context.SaveChanges();
            }
            """;
        const string config = """
            {
              "enforcement": {
                "directDbContextAccess": {
                  "enabled": true,
                  "allowedNamespaces": ["Sample.Infrastructure"]
                }
              }
            }
            """;

        var diagnostics = await AnalyzeAsync(source, config);

        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Id == "MGEF1002");
    }

    [Fact]
    public async Task DirectAccessSeverityComesFromMagicEfConfiguration()
    {
        const string source = """
            using Microsoft.EntityFrameworkCore;
            namespace Sample;
            public partial class Widget { public long Id { get; set; } }
            public class AppDbContext : DbContext { public DbSet<Widget> Widgets => Set<Widget>(); }
            public class Service { public DbSet<Widget> Query(AppDbContext context) => context.Widgets; }
            """;
        const string config = """
            { "enforcement": { "directDbContextAccess": { "enabled": true, "severity": "warning" } } }
            """;

        var diagnostics = await AnalyzeAsync(source, config);

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Id == "MGEF1001" && diagnostic.Severity == DiagnosticSeverity.Warning);
    }

    [Fact]
    public async Task DirectSaveChangesSeverityComesFromMagicEfConfiguration()
    {
        const string source = """
            using Microsoft.EntityFrameworkCore;
            namespace Sample;
            public partial class Widget { public long Id { get; set; } }
            public class AppDbContext : DbContext { public DbSet<Widget> Widgets => Set<Widget>(); }
            public class Service { public int Save(AppDbContext context) => context.SaveChanges(); }
            """;
        const string config = """
            { "enforcement": { "directDbContextAccess": { "enabled": true, "severity": "warning" } } }
            """;

        var diagnostics = await AnalyzeAsync(source, config);

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Id == "MGEF1002" && diagnostic.Severity == DiagnosticSeverity.Warning);
    }

    private static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string source, string? configuration = null)
    {
        var trustedAssemblies = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path));
        var references = trustedAssemblies
            .Append(MetadataReference.CreateFromFile(typeof(DbContext).Assembly.Location))
            .GroupBy(reference => reference.Display, StringComparer.Ordinal)
            .Select(group => group.First());
        var compilation = CSharpCompilation.Create(
            "AnalyzerTarget",
            [CSharpSyntaxTree.ParseText(source, path: "Entity.cs")],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var additionalFiles = configuration is null
            ? ImmutableArray<AdditionalText>.Empty
            : ImmutableArray.Create<AdditionalText>(new InMemoryAdditionalText("magicef.json", configuration));
        return await compilation.WithAnalyzers(
            ImmutableArray.Create<DiagnosticAnalyzer>(new MagicEfProtocolAnalyzer()),
            new AnalyzerOptions(additionalFiles)).GetAnalyzerDiagnosticsAsync();
    }

    private sealed class InMemoryAdditionalText(string path, string content) : AdditionalText
    {
        public override string Path { get; } = path;

        public override SourceText GetText(CancellationToken cancellationToken = default)
            => SourceText.From(content);
    }
}
