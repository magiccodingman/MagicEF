using System.Diagnostics;
using MagicEF.Cli;

namespace MagicEF.IntegrationTests;

public sealed class EndToEndTests
{
    [Fact]
    public async Task ToolScaffoldsSqliteCompositeKeyProtocolAndPreservesCustomCode()
    {
#if NET11_0
        const string targetFramework = "net11.0";
        const string efVersion = "11.0.0";
        const string sqliteBundle = "3.0.5";
#else
        const string targetFramework = "net10.0";
        const string efVersion = "10.0.9";
        const string sqliteBundle = "2.1.12";
#endif
        var repositoryRoot = FindRepositoryRoot();
        var target = Path.Combine(Path.GetTempPath(), "magicef-e2e-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(target);
        try
        {
            var protocolProject = Path.Combine(repositoryRoot, "src", "MagicEF.Protocol", "MagicEF.Protocol.csproj");
            await File.WriteAllTextAsync(Path.Combine(target, "Target.csproj"), $$"""
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup>
                    <TargetFramework>{{targetFramework}}</TargetFramework>
                    <CopyLocalLockFileAssemblies>true</CopyLocalLockFileAssemblies>
                    <Nullable>enable</Nullable>
                    <ImplicitUsings>disable</ImplicitUsings>
                  </PropertyGroup>
                  <ItemGroup>
                    <ProjectReference Include="{{protocolProject}}" />
                    <PackageReference Include="Microsoft.EntityFrameworkCore.Design" Version="{{efVersion}}" />
                    <PackageReference Include="Microsoft.EntityFrameworkCore.Sqlite" Version="{{efVersion}}" />
                    <PackageReference Include="SQLitePCLRaw.bundle_e_sqlite3" Version="{{sqliteBundle}}" />
                  </ItemGroup>
                </Project>
                """);
            await File.WriteAllTextAsync(Path.Combine(target, "Model.cs"), """
                using Microsoft.EntityFrameworkCore;
                using Microsoft.EntityFrameworkCore.Design;

                namespace Target;

                public class Enrollment
                {
                    public long ClientId { get; set; }
                    public int ProgramId { get; set; }
                }

                public sealed class TargetDbContext(DbContextOptions<TargetDbContext> options) : DbContext(options)
                {
                    public DbSet<Enrollment> Enrollments => Set<Enrollment>();

                    protected override void OnModelCreating(ModelBuilder modelBuilder)
                        => modelBuilder.Entity<Enrollment>().HasKey(entity => new { entity.ClientId, entity.ProgramId });
                }

                public class CustomRepositoryBase<TEntity>(DbContext context)
                    : MagicEF.Protocol.RepositoryBase<TEntity>(context)
                    where TEntity : class
                {
                }

                public sealed class TargetDbContextFactory : IDesignTimeDbContextFactory<TargetDbContext>
                {
                    public TargetDbContext CreateDbContext(string[] args)
                        => new(new DbContextOptionsBuilder<TargetDbContext>()
                            .UseSqlite("Data Source=design-time.db")
                            .Options);
                }
                """);

            var cliAssembly = typeof(CliApplication).Assembly.Location;
            Assert.Equal(0, (await RunAsync(target, "dotnet", "build", "Target.csproj", "--nologo")).ExitCode);
            Assert.Equal(0, (await RunAsync(
                target, "dotnet", cliAssembly, "init", "--project", "Target.csproj", "--context", "TargetDbContext")).ExitCode);

            var model = Path.Combine(target, "Model.cs");
            var modelBeforeConflict = await File.ReadAllTextAsync(model);
            var generated = Path.Combine(target, "MagicEF.Generated", "RepositoryRegistration.g.cs");
            Directory.CreateDirectory(Path.GetDirectoryName(generated)!);
            await File.WriteAllTextAsync(generated, "// developer-owned collision\n");

            var conflictingSync = await RunAsync(
                target, "dotnet", cliAssembly, "sync", "--apply-safe-fixes");

            Assert.Equal(1, conflictingSync.ExitCode);
            Assert.Contains("MGEF0102", conflictingSync.Output);
            Assert.Equal(modelBeforeConflict, await File.ReadAllTextAsync(model));
            File.Delete(generated);

            var firstSync = await RunAsync(
                target, "dotnet", cliAssembly, "sync", "--apply-safe-fixes");
            Assert.True(firstSync.ExitCode == 0, firstSync.Output + Environment.NewLine + firstSync.Error);

            var repository = Path.Combine(target, "Repositories", "EnrollmentRepository.cs");
            Assert.True(File.Exists(repository));
            Assert.Contains("GetById(long clientId, int programId)", await File.ReadAllTextAsync(repository));
            Assert.Contains(
                "AddMagicEfDataSession<global::Target.TargetDbContext>(services)",
                await File.ReadAllTextAsync(generated));
            var repositoryContent = await File.ReadAllTextAsync(repository);
            var closingBrace = repositoryContent.LastIndexOf('}');
            var customRepository = repositoryContent.Insert(
                closingBrace,
                "    public string CustomQueryMarker() => \"preserved\";\n");
            await File.WriteAllTextAsync(repository, customRepository);
            var generatedBefore = await File.ReadAllTextAsync(generated);

            var secondSync = await RunAsync(target, "dotnet", cliAssembly, "sync");
            Assert.True(secondSync.ExitCode == 0, secondSync.Output + Environment.NewLine + secondSync.Error);
            Assert.Equal(customRepository, await File.ReadAllTextAsync(repository));
            Assert.Equal(generatedBefore, await File.ReadAllTextAsync(generated));

            var validation = await RunAsync(target, "dotnet", cliAssembly, "validate", "--format", "json");
            Assert.True(validation.ExitCode == 0, validation.Output + Environment.NewLine + validation.Error);
            Assert.Contains("\"success\": true", validation.Output);
            Assert.Equal(0, (await RunAsync(target, "dotnet", "build", "Target.csproj", "--nologo")).ExitCode);

            var invalidRepository = customRepository.Replace(
                "global::MagicEF.Protocol.RepositoryBase<global::Target.Enrollment>",
                "global::Target.CustomRepositoryBase<global::Target.Enrollment>",
                StringComparison.Ordinal);
            await File.WriteAllTextAsync(repository, invalidRepository);
            var collisionDryRun = await RunAsync(target, "dotnet", cliAssembly, "sync", "--dry-run");
            Assert.Equal(1, collisionDryRun.ExitCode);
            Assert.Contains("MGEF0006", collisionDryRun.Output);
        }
        finally
        {
            Directory.Delete(target, recursive: true);
        }
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "MagicEF.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("Could not find the MagicEF repository root.");
    }

    private static async Task<ProcessOutput> RunAsync(string workingDirectory, string fileName, params string[] arguments)
    {
        var startInfo = new ProcessStartInfo(fileName)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException($"Could not start {fileName}.");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        return new ProcessOutput(process.ExitCode, await output, await error);
    }

    private sealed record ProcessOutput(int ExitCode, string Output, string Error);
}
