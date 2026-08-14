using MagicEF.Core.Files;
using MagicEF.Core.Metadata;
using Microsoft.CodeAnalysis.CSharp;

namespace MagicEF.Core.Tests;

public sealed class PartialClassFixerTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "magicef-partial-" + Guid.NewGuid().ToString("N"));

    public PartialClassFixerTests() => Directory.CreateDirectory(_directory);

    [Fact]
    public void AddsOnlyAValidPartialModifier()
    {
        var path = Path.Combine(_directory, "Widget.cs");
        File.WriteAllText(path, "namespace Sample;\npublic class Widget { }\n");
        var entity = new EntityDescriptor(
            "Sample.Widget", "Widget", "Sample", path, false, false, false, false,
            null, [], [], null, null);

        Assert.True(new PartialClassFixer().Apply(entity));

        var updated = File.ReadAllText(path);
        Assert.Contains("public partial class Widget", updated);
        Assert.DoesNotContain(
            CSharpSyntaxTree.ParseText(updated).GetDiagnostics(),
            diagnostic => diagnostic.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error);
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);
}
