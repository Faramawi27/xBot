using System.Text.Json;

namespace SilkroadBot.Domain.Navigation;

/// <summary>
/// Reads xBot's documented, versioned navigation-graph JSON format.
/// This is not a Silkroad Media.pk2 or client map parser.
/// </summary>
public static class NavigationGraphJsonReader
{
    public const int CurrentSchemaVersion = 1;
    public const int MaximumDocumentBytes = 10 * 1024 * 1024;

    public static NavigationGraph Read(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (System.Text.Encoding.UTF8.GetByteCount(json) > MaximumDocumentBytes)
            throw new FormatException("Navigation graph document exceeds the 10 MiB limit.");

        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions
            {
                MaxDepth = 32,
                AllowTrailingCommas = false,
                CommentHandling = JsonCommentHandling.Disallow
            });
            var root = document.RootElement;
            RequireObject(root, "document");
            EnsureProperties(root, "schemaVersion", "nodes", "edges");

            var version = RequiredInt(root, "schemaVersion");
            if (version != CurrentSchemaVersion)
                throw new FormatException($"Unsupported navigation graph schema version: {version}.");

            var nodeArray = RequiredArray(root, "nodes");
            var edgeArray = RequiredArray(root, "edges");
            if (nodeArray.GetArrayLength() is < 1 or > 100_000)
                throw new FormatException("Node count must be between 1 and 100000.");
            if (edgeArray.GetArrayLength() > 500_000)
                throw new FormatException("Edge count cannot exceed 500000.");

            var nodes = new List<NavigationNode>(nodeArray.GetArrayLength());
            foreach (var item in nodeArray.EnumerateArray())
            {
                RequireObject(item, "node");
                EnsureProperties(item, "id", "x", "y", "region");
                var id = RequiredString(item, "id", 128);
                var x = RequiredInt(item, "x");
                var y = RequiredInt(item, "y");
                var region = OptionalString(item, "region", 128);
                nodes.Add(new NavigationNode(id, x, y, region));
            }

            var edges = new List<NavigationEdge>(edgeArray.GetArrayLength());
            foreach (var item in edgeArray.EnumerateArray())
            {
                RequireObject(item, "edge");
                EnsureProperties(item, "from", "to", "cost", "bidirectional");
                var from = RequiredString(item, "from", 128);
                var to = RequiredString(item, "to", 128);
                if (!item.TryGetProperty("cost", out var costElement) ||
                    costElement.ValueKind != JsonValueKind.Number ||
                    !costElement.TryGetDouble(out var cost) ||
                    !double.IsFinite(cost) || cost <= 0)
                    throw new FormatException("Every edge must have a finite positive numeric cost.");
                var bidirectional = OptionalBoolean(item, "bidirectional", true);
                edges.Add(new NavigationEdge(from, to, cost, bidirectional));
            }

            try { return new NavigationGraph(nodes, edges); }
            catch (ArgumentException exception)
            {
                throw new FormatException("Navigation graph contains invalid or inconsistent nodes/edges.", exception);
            }
        }
        catch (JsonException exception)
        {
            throw new FormatException("Navigation graph JSON is malformed or exceeds the supported depth.", exception);
        }
    }

    private static void RequireObject(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object)
            throw new FormatException($"The {name} must be a JSON object.");
    }

    private static void EnsureProperties(JsonElement element, params string[] allowed)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            if (!seen.Add(property.Name))
                throw new FormatException($"Duplicate property '{property.Name}' is not allowed.");
            if (!allowed.Contains(property.Name, StringComparer.Ordinal))
                throw new FormatException($"Unknown property '{property.Name}' is not allowed.");
        }
    }

    private static JsonElement RequiredArray(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Array)
            throw new FormatException($"Required array '{name}' is missing.");
        return value;
    }

    private static string RequiredString(JsonElement parent, string name, int maximumLength)
    {
        if (!parent.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String)
            throw new FormatException($"Required string '{name}' is missing.");
        var result = value.GetString();
        if (string.IsNullOrWhiteSpace(result) || result.Length > maximumLength)
            throw new FormatException($"String '{name}' must contain 1 to {maximumLength} characters.");
        return result;
    }

    private static string? OptionalString(JsonElement parent, string name, int maximumLength)
    {
        if (!parent.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
            return null;
        if (value.ValueKind != JsonValueKind.String)
            throw new FormatException($"Optional property '{name}' must be a string or null.");
        var result = value.GetString();
        if (result is not null && result.Length > maximumLength)
            throw new FormatException($"String '{name}' cannot exceed {maximumLength} characters.");
        return result;
    }

    private static int RequiredInt(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value) ||
            value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var result))
            throw new FormatException($"Required 32-bit integer '{name}' is missing or invalid.");
        return result;
    }

    private static bool OptionalBoolean(JsonElement parent, string name, bool defaultValue)
    {
        if (!parent.TryGetProperty(name, out var value)) return defaultValue;
        if (value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new FormatException($"Optional property '{name}' must be boolean.");
        return value.GetBoolean();
    }
}
