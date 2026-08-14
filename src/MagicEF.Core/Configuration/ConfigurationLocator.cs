namespace MagicEF.Core.Configuration;

public static class ConfigurationLocator
{
    public static string Find(string? suppliedPath, string currentDirectory)
    {
        if (!string.IsNullOrWhiteSpace(suppliedPath))
        {
            return Path.GetFullPath(suppliedPath, currentDirectory);
        }

        for (var directory = new DirectoryInfo(Path.GetFullPath(currentDirectory));
             directory is not null;
             directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "magicef.json");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new ConfigurationException(
            $"No magicef.json was found from {currentDirectory} upward. Run 'magicef init' or supply --config <path>.");
    }
}

