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

    [Fact]
    public void RegistrationAddsOneContextSpecificDataSessionForWritableRepositories()
    {
        var root = Path.GetTempPath();
        var loaded = new LoadedConfiguration(
            new MagicEfConfiguration { Project = "Sample.csproj", Context = "Sample.AppDbContext" },
            Path.Combine(root, "magicef.json"),
            Path.Combine(root, "Sample.csproj"),
            root);
        var first = Entity("Widget", new PropertyDescriptor("Id", "long", false));
        var second = Entity("Audit", new PropertyDescriptor("Id", "long", false));
        var model = new ModelSnapshot(
            "Sample.csproj", "net10.0", "Sample.AppDbContext", [], [first, second], [], null, "10.0.9");

        var registration = new CodeRenderer().RenderRegistration(loaded, model, [first, second]);

        Assert.Contains(
            "AddMagicEfDataSession<global::Sample.AppDbContext>(services)",
            registration.Content);
        Assert.Equal(
            1,
            registration.Content.Split("AddMagicEfDataSession", StringSplitOptions.None).Length - 1);
    }

    [Fact]
    public void RegistrationOmitsDataSessionWhenEveryRepositoryIsReadOnly()
    {
        var root = Path.GetTempPath();
        var loaded = new LoadedConfiguration(
            new MagicEfConfiguration { Project = "Sample.csproj", Context = "Sample.AppDbContext" },
            Path.Combine(root, "magicef.json"),
            Path.Combine(root, "Sample.csproj"),
            root);
        var projection = new EntityDescriptor(
            "Sample.SearchProjection",
            "SearchProjection",
            "Sample",
            null,
            true,
            false,
            true,
            true,
            null,
            [],
            [],
            "SearchProjection",
            null);
        var model = new ModelSnapshot(
            "Sample.csproj", "net10.0", "Sample.AppDbContext", [], [projection], [], null, "10.0.9");

        var registration = new CodeRenderer().RenderRegistration(loaded, model, [projection]);

        Assert.DoesNotContain("AddMagicEfDataSession", registration.Content);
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
