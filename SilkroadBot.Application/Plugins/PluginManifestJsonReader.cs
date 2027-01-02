using System.Text.Json;
using System.Text.Json.Serialization;

namespace SilkroadBot.Application.Plugins;

public static class PluginManifestJsonReader
{
    public const int MaximumManifestBytes = 64 * 1024;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 8
    };

    public static bool TryRead(
        ReadOnlySpan<byte> json,
        out PluginManifest? manifest,
        out IReadOnlyList<PluginPermission> requestedPermissions,
        out string error)
    {
        manifest = null;
        requestedPermissions = Array.Empty<PluginPermission>();
        error = string.Empty;

        if (json.Length == 0 || json.Length > MaximumManifestBytes)
        {
            error = "Manifest must be between 1 byte and 64 KiB.";
            return false;
        }

        try
        {
            manifest = JsonSerializer.Deserialize<PluginManifest>(json, Options);
        }
        catch (JsonException)
        {
            error = "Manifest JSON is malformed or contains unsupported fields.";
            return false;
        }
        catch (NotSupportedException)
        {
            error = "Manifest JSON contains an unsupported value.";
            return false;
        }

        if (!PluginManifestValidator.TryValidate(
                manifest, out requestedPermissions, out error))
        {
            manifest = null;
            return false;
        }

        return true;
    }
}
