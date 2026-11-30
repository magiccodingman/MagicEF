using System.Text.Json;

namespace MagicEF.Core.ClientPersistence;

/// <summary>Compares the packaged Android model evidence with protected persistence declarations.</summary>
public static class AndroidPersistenceValidator
{
    public static IReadOnlyList<ClientPersistenceDiagnostic> Validate(JsonElement declaration, IReadOnlyList<JsonElement> evidence)
    {
        var diagnostics = new List<ClientPersistenceDiagnostic>();
        var expected = declaration.GetProperty("contracts").EnumerateObject()
            .Where(operation => operation.Value.TryGetProperty("android", out _))
            .ToDictionary(operation => operation.Name, operation => operation.Value, StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var observed in evidence)
        {
            var name = observed.GetProperty("operation").GetString() ?? "";
            if (observed.GetProperty("version").GetInt32() != 1 || !expected.TryGetValue(name, out var contract) || !seen.Add(name))
            {
                diagnostics.Add(new("MGEFC006", name, "Android evidence is unknown, duplicated, or uses an unsupported format."));
                continue;
            }

            var platform = contract.GetProperty("android");
            if (observed.GetProperty("repositoryInterface").GetString() != contract.GetProperty("interface").GetString() ||
                !Names(observed, "tables").SequenceEqual(Names(platform, "tables"), StringComparer.Ordinal) ||
                observed.GetProperty("latestMigration").GetString() != platform.GetProperty("latestMigration").GetString())
                diagnostics.Add(new("MGEFC007", name, "Android repository, physical tables, or migration head differ from the declaration."));

            if (observed.GetProperty("provider").GetString() != platform.GetProperty("provider").GetString() ||
                string.IsNullOrWhiteSpace(observed.GetProperty("cipherVersion").GetString()))
                diagnostics.Add(new("MGEFC008", name, "Required Android encryption provider evidence is missing."));
        }

        foreach (var name in expected.Keys.Order(StringComparer.Ordinal))
            if (!seen.Contains(name))
                diagnostics.Add(new("MGEFC009", name, "Required packaged Android model evidence was not supplied."));

        return diagnostics;
    }

    private static IEnumerable<string> Names(JsonElement authority, string property) =>
        authority.GetProperty(property).EnumerateArray()
            .Select(item => item.GetString() is { Length: > 0 } name ? name : throw new JsonException("Invalid table name."))
            .Order(StringComparer.Ordinal);
}
