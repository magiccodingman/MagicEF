using MagicEF.Core.Configuration;
using MagicEF.Core.Generation;
using MagicEF.Core.Metadata;
using MagicEF.Core.Protocol;

namespace MagicEF.Core.Tests;

public sealed class CodeRendererTests
{
    [Fact]
    public void CompositePrimaryKeyProducesStronglyTypedMethodsInKeyOrder()
    {
        var root = Path.GetTempPath();
        var loaded = new LoadedConfiguration(
            new MagicEfConfiguration { Project = "Sample.csproj", Context = "Sample.AppDbContext" },
            Path.Combine(root, "magicef.json"),
            Path.Combine(root, "Sample.csproj"),
            root);
        var entity = Entity("Enrollment",
            new PropertyDescriptor("ClientId", "long", false),
            new PropertyDescriptor("ProgramId", "int", false));
        var model = new ModelSnapshot("Sample.csproj", "net10.0", "Sample.AppDbContext", [], [entity], [], null, "10.0.9");

        var repository = new CodeRenderer().RenderEntity(loaded, model, entity)
            .Single(artifact => artifact.Kind == ProtocolArtifactKind.Repository);

        Assert.Contains("GetById(long clientId, int programId)", repository.Content);
        Assert.Contains("entity.ClientId == clientId && entity.ProgramId == programId", repository.Content);
        Assert.DoesNotContain("object id", repository.Content);
        Assert.DoesNotContain("Dictionary", repository.Content);
    }

    [Fact]
    public void ShadowPrimaryKeyUsesEfProperty()
    {
        var root = Path.GetTempPath();
        var loaded = new LoadedConfiguration(
            new MagicEfConfiguration { Project = "Sample.csproj", Context = "Sample.AppDbContext" },
            Path.Combine(root, "magicef.json"),
            Path.Combine(root, "Sample.csproj"),
            root);
        var entity = Entity("Audit", new PropertyDescriptor("TenantId", "System.Guid", false, true));
        var model = new ModelSnapshot("Sample.csproj", "net10.0", "Sample.AppDbContext", [], [entity], [], null, "10.0.9");

        var repository = new CodeRenderer().RenderEntity(loaded, model, entity)
            .Single(artifact => artifact.Kind == ProtocolArtifactKind.Repository);

        Assert.Contains("EF.Property<global::System.Guid>(entity, \"TenantId\")", repository.Content);
    }

    private static EntityDescriptor Entity(string name, params PropertyDescriptor[] key)
        => new(
            "Sample." + name,
            name,
            "Sample",
            null,
            true,
            false,
            false,
            false,
            new PrimaryKeyDescriptor(key),
            key,
            [],
            name,
            null);
}
