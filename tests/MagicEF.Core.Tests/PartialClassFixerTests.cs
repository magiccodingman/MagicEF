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

    [Fact]
    public void PlanningIsReadOnlyAndApplyingAStaleFixFailsClosed()
    {
        var path = Path.Combine(_directory, "Widget.cs");
        const string original = "namespace Sample;\npublic class Widget { }\n";
        File.WriteAllText(path, original);
        var entity = new EntityDescriptor(
            "Sample.Widget", "Widget", "Sample", path, false, false, false, false,
            null, [], [], null, null);
        var fixer = new PartialClassFixer();

        var fix = Assert.IsType<PartialClassFix>(fixer.Plan(entity));

        Assert.Equal(original, File.ReadAllText(path));
        const string concurrentlyEdited = "namespace Sample;\n// concurrent edit\npublic class Widget { }\n";
        File.WriteAllText(path, concurrentlyEdited);
        Assert.Throws<IOException>(() => fixer.Apply(fix));
        Assert.Equal(concurrentlyEdited, File.ReadAllText(path));
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);
}
