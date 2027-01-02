namespace SilkroadBot.Application.Plugins;

/// <summary>
/// Holds explicitly approved plugin capabilities and persists changes through the configured store.
/// </summary>
public sealed class PluginPermissionGrantStore
{
    private readonly object _sync = new();
    private readonly IPluginPermissionGrantPersistence? _persistence;
    private Dictionary<string, HashSet<PluginPermission>> _grants =
        new(StringComparer.Ordinal);

    public PluginPermissionGrantStore(IPluginPermissionGrantPersistence? persistence = null)
    {
        _persistence = persistence;
        if (persistence is null)
            return;

        foreach (var (pluginId, permissions) in persistence.Load())
        {
            ValidatePluginId(pluginId);
            var valid = permissions.Where(Enum.IsDefined).ToHashSet();
            if (valid.Count > 0)
                _grants.Add(pluginId, valid);
        }
    }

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
            if (_grants.TryGetValue(pluginId, out var current) && current.Contains(permission))
                return false;

            var next = CloneGrants();
            if (!next.TryGetValue(pluginId, out var permissions))
                next.Add(pluginId, permissions = []);
            permissions.Add(permission);
            Persist(next);
            _grants = next;
            return true;
        }
    }

    /// <summary>Revokes one previously granted capability.</summary>
    public bool Revoke(string pluginId, PluginPermission permission)
    {
        Validate(pluginId, permission);
        lock (_sync)
        {
            if (!_grants.TryGetValue(pluginId, out var current) || !current.Contains(permission))
                return false;

            var next = CloneGrants();
            next[pluginId].Remove(permission);
            if (next[pluginId].Count == 0)
                next.Remove(pluginId);
            Persist(next);
            _grants = next;
            return true;
        }
    }

    /// <summary>Removes every grant for a plugin, for example when it is uninstalled.</summary>
    public bool ClearPlugin(string pluginId)
    {
        ValidatePluginId(pluginId);
        lock (_sync)
        {
            if (!_grants.ContainsKey(pluginId))
                return false;
            var next = CloneGrants();
            next.Remove(pluginId);
            Persist(next);
            _grants = next;
            return true;
        }
    }

    private Dictionary<string, HashSet<PluginPermission>> CloneGrants() =>
        _grants.ToDictionary(
            pair => pair.Key,
            pair => new HashSet<PluginPermission>(pair.Value),
            StringComparer.Ordinal);

    private void Persist(Dictionary<string, HashSet<PluginPermission>> grants)
    {
        if (_persistence is null)
            return;
        var snapshot = grants.ToDictionary(
            pair => pair.Key,
            pair => (IReadOnlyList<PluginPermission>)Array.AsReadOnly(pair.Value.Order().ToArray()),
            StringComparer.Ordinal);
        _persistence.Save(snapshot);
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
