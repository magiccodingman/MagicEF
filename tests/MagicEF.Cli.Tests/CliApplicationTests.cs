using MagicEF.Cli;

namespace MagicEF.Cli.Tests;

public sealed class CliApplicationTests
{
    [Fact]
    public async Task HelpListsConventionalCommands()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = await CliApplication.RunAsync(["--help"], output, error, Directory.GetCurrentDirectory());

        Assert.Equal(0, exitCode);
        Assert.Contains("magicef sync", output.ToString());
        Assert.Contains("magicef validate", output.ToString());
    }

    [Fact]
    public async Task UnknownCommandReturnsUsageExitCode()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = await CliApplication.RunAsync(["migrate"], output, error, Directory.GetCurrentDirectory());

        Assert.Equal(2, exitCode);
        Assert.Contains("Unknown command", error.ToString());
    }

    [Fact]
    public async Task VersionReturnsSuccess()
    {
        using var output = new StringWriter();

        var exitCode = await CliApplication.RunAsync(["--version"], output, TextWriter.Null, Directory.GetCurrentDirectory());

        Assert.Equal(0, exitCode);
        Assert.Matches("^[0-9]+\\.[0-9]+\\.[0-9]+", output.ToString());
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public async Task ClientValidationComparesTheDeclaredPublicBoundary(bool exposePayload, int expectedExit)
    {
        var scratch = Directory.CreateTempSubdirectory("magicef-client-");
        try
        {
            await File.WriteAllTextAsync(Path.Combine(scratch.FullName, "contracts.json"), """
                {"version":1,"contracts":{"example":{"browser":{"revision":"0002","schema":"example",
                "store":"pending","publicFields":["Id"],"requiredFields":["Id","Payload"]}}}}
                """);
            var exposed = exposePayload ? """["Id","Payload"]""" : """["Id"]""";
            await File.WriteAllTextAsync(Path.Combine(scratch.FullName, "0002.json"), $$"""
                {"schemaId":"example","requiredCapabilities":["authenticatedMigrationsV1"],
                "stores":[{"name":"pending","exposedFields":{{exposed}},"fields":[{"name":"Id"},{"name":"Payload"}]}]}
                """);

            using var output = new StringWriter();
            var result = await CliApplication.RunAsync(
                ["client-validate", "--contract", "contracts.json", "--browser-schema", "0002.json", "--format", "json"],
                output, TextWriter.Null, scratch.FullName);

            Assert.Equal(expectedExit, result);
            using var json = System.Text.Json.JsonDocument.Parse(output.ToString());
            Assert.Equal(!exposePayload, json.RootElement.GetProperty("success").GetBoolean());
            if (exposePayload)
                Assert.Equal("MGEFC004", json.RootElement.GetProperty("diagnostics")[0].GetProperty("code").GetString());
        }
        finally
        {
            scratch.Delete(recursive: true);
        }
    }
}

