namespace SilkroadBot.Application.Plugins;

/// <summary>
/// Holds user-approved plugin capabilities for the current application session.
/// Discovery and manifest requests never add grants automatically.
/// </summary>
public sealed class PluginPermissionGrantStore
{
    private readonly object _sync = new();
    private readonly Dictionary<string, HashSet<PluginPermission>> _grants =
        new(StringComparer.Ordinal);

    public bool IsGranted(string pluginId, PluginPermission permission)
    {
        Validate(pluginId, permission);
        lock (_sync)
            return _grants.TryGetValue(pluginId, out var permissions) && permissions.Contains(permission);
    }

    public IReadOnlyList<PluginPermission> GetGrantedPermissions(string pluginId)
    {
        ValidatePluginId(pluginId);
        lock (_sync)
        {
            if (!_grants.TryGetValue(pluginId, out var permissions))
                return Array.Empty<PluginPermission>();

            return Array.AsReadOnly(permissions.Order().ToArray());
        }
    }

    /// <summary>Explicitly grants one capability after the host's approval flow calls this method.</summary>
    public bool Grant(string pluginId, PluginPermission permission)
    {
        Validate(pluginId, permission);
        lock (_sync)
        {
            if (!_grants.TryGetValue(pluginId, out var permissions))
            {
                permissions = [];
                _grants.Add(pluginId, permissions);
            }

            return permissions.Add(permission);
        }
    }

    /// <summary>Revokes one previously granted capability.</summary>
    public bool Revoke(string pluginId, PluginPermission permission)
    {
        Validate(pluginId, permission);
        lock (_sync)
        {
            if (!_grants.TryGetValue(pluginId, out var permissions) || !permissions.Remove(permission))
                return false;

            if (permissions.Count == 0)
                _grants.Remove(pluginId);

            return true;
        }
    }

    /// <summary>Removes every grant for a plugin, for example when it is uninstalled.</summary>
    public bool ClearPlugin(string pluginId)
    {
        ValidatePluginId(pluginId);
        lock (_sync)
            return _grants.Remove(pluginId);
    }

    private static void Validate(string pluginId, PluginPermission permission)
    {
        ValidatePluginId(pluginId);
        if (!Enum.IsDefined(permission))
            throw new ArgumentOutOfRangeException(nameof(permission));
    }

    private static void ValidatePluginId(string pluginId)
    {
        if (string.IsNullOrWhiteSpace(pluginId) ||
            !string.Equals(pluginId, pluginId.Trim(), StringComparison.Ordinal))
            throw new ArgumentException("A non-empty plugin ID without surrounding whitespace is required.", nameof(pluginId));
    }
}
