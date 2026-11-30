namespace MagicEF.Core.Workspaces;

public static class ProjectLocator
{
    public static string Find(string? suppliedPath, string currentDirectory)
    {
        if (!string.IsNullOrWhiteSpace(suppliedPath))
        {
            var supplied = Path.GetFullPath(suppliedPath, currentDirectory);
            if (File.Exists(supplied) && supplied.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
            {
                return supplied;
            }

            throw new FileNotFoundException($"Project was not found: {supplied}");
        }

        var projects = Directory.GetFiles(currentDirectory, "*.csproj", SearchOption.TopDirectoryOnly);
        return projects.Length switch
        {
            1 => Path.GetFullPath(projects[0]),
            0 => throw new FileNotFoundException(
                $"No .csproj was found in {currentDirectory}. Supply --project <path>."),
            _ => throw new InvalidOperationException(
                $"Multiple projects were found in {currentDirectory}. Supply --project <path>.")
        };
    }
}

