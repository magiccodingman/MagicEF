using System.Text.Json;

namespace MagicEF.Core.ClientPersistence;

public sealed record ClientPersistenceDiagnostic(string Code, string Operation, string Message);

/// <summary>Checks declared browser storage obligations against a Magic IndexedDB schema export.</summary>
public static class BrowserPersistenceValidator
{
    public static IReadOnlyList<ClientPersistenceDiagnostic> Validate(JsonElement declaration, JsonElement schema, string revision)
    {
        var diagnostics = new List<ClientPersistenceDiagnostic>();
        var contracts = declaration.GetProperty("contracts");
        if (declaration.GetProperty("version").GetInt32() != 1 || contracts.GetPropertyCount() == 0)
            return [new("MGEFC001", "", "Unsupported or empty client persistence declaration.")];

        foreach (var operation in contracts.EnumerateObject())
        {
            var browser = operation.Value.GetProperty("browser");
            if (Text(browser, "revision") != revision || Text(browser, "schema") != Text(schema, "schemaId") ||
                !Strings(schema, "requiredCapabilities").Contains("authenticatedMigrationsV1", StringComparer.Ordinal))
            {
                diagnostics.Add(new("MGEFC002", operation.Name, "The pinned browser schema or authenticated migration capability is missing."));
                continue;
            }

            var name = Text(browser, "store");
            var matches = schema.GetProperty("stores").EnumerateArray().Where(store => Text(store, "name") == name).ToArray();
            if (matches.Length != 1)
            {
                diagnostics.Add(new("MGEFC003", operation.Name, "The declared browser store is missing or ambiguous."));
                continue;
            }

            var store = matches[0];
            if (!Strings(store, "exposedFields").Order(StringComparer.Ordinal)
                .SequenceEqual(Strings(browser, "publicFields").Order(StringComparer.Ordinal)))
                diagnostics.Add(new("MGEFC004", operation.Name, "The browser public field boundary differs from its declaration."));

            var fields = store.GetProperty("fields").EnumerateArray().Select(field => Text(field, "name")).ToHashSet(StringComparer.Ordinal);
            if (!fields.IsSupersetOf(Strings(browser, "requiredFields")))
                diagnostics.Add(new("MGEFC005", operation.Name, "The declared protected browser fields are missing."));
        }

        return diagnostics;
    }

    private static string Text(JsonElement element, string property) => RequireString(element.GetProperty(property));

    private static string RequireString(JsonElement value) =>
        value.GetString() is { Length: > 0 } text ? text : throw new JsonException("A schema field name is empty.");
    private static IEnumerable<string> Strings(JsonElement element, string property) =>
        element.GetProperty(property).EnumerateArray().Select(RequireString);
}
