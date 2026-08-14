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
}

