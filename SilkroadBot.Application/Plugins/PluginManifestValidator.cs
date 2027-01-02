using System.Text.RegularExpressions;

namespace SilkroadBot.Application.Plugins;

public static partial class PluginManifestValidator
{
    public const string SupportedApiVersion = "1.0";
    private const int MaximumIdLength = 64;

    private static readonly IReadOnlyDictionary<string, PluginPermission> PermissionNames =
        new Dictionary<string, PluginPermission>(StringComparer.Ordinal)
        {
            ["character.read"] = PluginPermission.CharacterRead,
            ["skills.read"] = PluginPermission.SkillsRead,
            ["inventory.read"] = PluginPermission.InventoryRead,
            ["party.read"] = PluginPermission.PartyRead,
            ["pets.read"] = PluginPermission.PetsRead,
            ["ui.panel"] = PluginPermission.UiPanel,
            ["plugin.storage"] = PluginPermission.PluginStorage
        };

    public static bool TryValidate(
        PluginManifest? manifest,
        out IReadOnlyList<PluginPermission> requestedPermissions,
        out string error)
    {
        requestedPermissions = Array.Empty<PluginPermission>();
        error = string.Empty;

        if (manifest is null)
            return Fail("Manifest is missing.", out error);

        if (string.IsNullOrWhiteSpace(manifest.Id) ||
            manifest.Id.Length > MaximumIdLength ||
            !PluginIdRegex().IsMatch(manifest.Id))
            return Fail("Plugin ID must be 1-64 lowercase ASCII letters, digits, dots, or hyphens.", out error);

        if (string.IsNullOrWhiteSpace(manifest.Name) || manifest.Name.Length > 100)
            return Fail("Plugin name is required and must not exceed 100 characters.", out error);

        if (!IsVersion(manifest.Version))
            return Fail("Plugin version must use a numeric major.minor.patch format.", out error);

        if (!string.Equals(manifest.ApiVersion, SupportedApiVersion, StringComparison.Ordinal))
            return Fail($"Plugin API version '{SupportedApiVersion}' is required.", out error);

        if (!IsSafePythonEntryPoint(manifest.EntryPoint))
            return Fail("Entry point must be a relative .py path inside the plugin directory.", out error);

        if (manifest.Permissions is null)
            return Fail("Permissions list is required.", out error);

        var permissions = new List<PluginPermission>(manifest.Permissions.Count);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var permission in manifest.Permissions)
        {
            if (string.IsNullOrWhiteSpace(permission) ||
                !seen.Add(permission) ||
                !PermissionNames.TryGetValue(permission, out var parsed))
                return Fail("Permissions contain an unknown, empty, or duplicate capability.", out error);

            permissions.Add(parsed);
        }

        requestedPermissions = permissions.AsReadOnly();
        return true;
    }

    private static bool IsVersion(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;

        var parts = value.Split('.');
        return parts.Length == 3 &&
               parts.All(part => part.Length > 0 &&
                   part.All(char.IsAsciiDigit) &&
                   (part.Length == 1 || part[0] != '0'));
    }

    private static bool IsSafePythonEntryPoint(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            value.Length > 200 ||
            value.StartsWith('/') ||
            value.StartsWith('\\') ||
            value.Contains(':') ||
            !value.EndsWith(".py", StringComparison.OrdinalIgnoreCase))
            return false;

        var segments = value.Replace('\\', '/').Split('/');
        return segments.All(segment =>
            segment.Length > 0 && segment != "." && segment != ".." &&
            segment.IndexOfAny(Path.GetInvalidFileNameChars()) < 0);
    }

    private static bool Fail(string message, out string error)
    {
        error = message;
        return false;
    }

    [GeneratedRegex("^[a-z0-9](?:[a-z0-9-]{0,62}[a-z0-9])?(?:\\.[a-z0-9](?:[a-z0-9-]{0,62}[a-z0-9])?)*$", RegexOptions.CultureInvariant)]
    private static partial Regex PluginIdRegex();
}
