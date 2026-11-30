using MagicEF.Core.Metadata;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace MagicEF.Core.Files;

public sealed class PartialClassFixer
{
    public PartialClassFix? Plan(EntityDescriptor entity)
    {
        if (entity.IsPartial || string.IsNullOrWhiteSpace(entity.SourceLocation) || !File.Exists(entity.SourceLocation))
        {
            return null;
        }

        var original = File.ReadAllText(entity.SourceLocation);
        var root = CSharpSyntaxTree.ParseText(original).GetRoot();
        var declaration = root.DescendantNodes().OfType<ClassDeclarationSyntax>()
            .FirstOrDefault(candidate => candidate.Identifier.ValueText == entity.Name);
        if (declaration is null)
        {
            return null;
        }

        var partialToken = SyntaxFactory.Token(SyntaxKind.PartialKeyword)
            .WithTrailingTrivia(SyntaxFactory.Space);
        var updatedDeclaration = declaration.AddModifiers(partialToken);
        var updated = root.ReplaceNode(declaration, updatedDeclaration).ToFullString();
        return new PartialClassFix(entity.SourceLocation, original, updated);
    }

    public bool Apply(EntityDescriptor entity)
    {
        var fix = Plan(entity);
        if (fix is null)
        {
            return false;
        }

        Apply(fix);
        return true;
    }

    public void Apply(PartialClassFix fix)
    {
        var current = File.ReadAllText(fix.Path);
        if (!string.Equals(current, fix.OriginalContent, StringComparison.Ordinal))
        {
            throw new IOException($"Refusing to apply a stale partial-class fix: {fix.Path}");
        }

        var temporary = fix.Path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, fix.UpdatedContent);
            File.Move(temporary, fix.Path, true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }
}

public sealed record PartialClassFix(string Path, string OriginalContent, string UpdatedContent);
