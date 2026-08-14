using MagicEF.Core.Metadata;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace MagicEF.Core.Files;

public sealed class PartialClassFixer
{
    public bool Apply(EntityDescriptor entity)
    {
        if (entity.IsPartial || string.IsNullOrWhiteSpace(entity.SourceLocation) || !File.Exists(entity.SourceLocation))
        {
            return false;
        }

        var original = File.ReadAllText(entity.SourceLocation);
        var root = CSharpSyntaxTree.ParseText(original).GetRoot();
        var declaration = root.DescendantNodes().OfType<ClassDeclarationSyntax>()
            .FirstOrDefault(candidate => candidate.Identifier.ValueText == entity.Name);
        if (declaration is null)
        {
            return false;
        }

        var partialToken = SyntaxFactory.Token(SyntaxKind.PartialKeyword)
            .WithTrailingTrivia(SyntaxFactory.Space);
        var updatedDeclaration = declaration.AddModifiers(partialToken);
        var updated = root.ReplaceNode(declaration, updatedDeclaration).ToFullString();
        var temporary = entity.SourceLocation + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, updated);
            File.Move(temporary, entity.SourceLocation, true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }

        return true;
    }
}
