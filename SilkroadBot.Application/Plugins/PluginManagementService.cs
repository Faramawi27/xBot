using SilkroadBot.Application.Plugins.Runtime;

namespace SilkroadBot.Application.Plugins;

/// <summary>Coordinates safe plugin discovery, explicit permission grants, and worker lifecycle.</summary>
public sealed class PluginManagementService
{
    private readonly PluginManifestDiscovery _discovery;
    private readonly PluginPermissionGrantStore _grants;
    private readonly PluginWorkerSupervisor _workers;
    private readonly string _pluginsRoot;
    private readonly PluginUiPanelStore? _uiPanels;
    private readonly object _sync = new();
    private IReadOnlyList<PluginDescriptor> _plugins = Array.Empty<PluginDescriptor>();
    private IReadOnlyList<PluginDiscoveryIssue> _issues = Array.Empty<PluginDiscoveryIssue>();

    public PluginManagementService(
        PluginManifestDiscovery discovery,
        PluginPermissionGrantStore grants,
        PluginWorkerSupervisor workers,
        string? pluginsRoot = null,
        PluginUiPanelStore? uiPanels = null)
    {
        _discovery = discovery ?? throw new ArgumentNullException(nameof(discovery));
        _grants = grants ?? throw new ArgumentNullException(nameof(grants));
        _workers = workers ?? throw new ArgumentNullException(nameof(workers));
        _uiPanels = uiPanels;
        _pluginsRoot = pluginsRoot ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SilkroadBot", "Plugins");
    }

    public string PluginsRoot => _pluginsRoot;

    public PluginUiPanelSnapshot? GetUiPanel(string pluginId) => _uiPanels?.Get(pluginId);

    public event Action<PluginUiPanelSnapshot?>? UiPanelChanged
    {
        add { if (_uiPanels is not null) _uiPanels.PanelChanged += value; }
        remove { if (_uiPanels is not null) _uiPanels.PanelChanged -= value; }
    }

    public event Action<PluginWorkerStatus>? WorkerStatusChanged
    {
        add => _workers.StatusChanged += value;
        remove => _workers.StatusChanged -= value;
    }

    public PluginDiscoveryResult Refresh()
    {
        Directory.CreateDirectory(_pluginsRoot);
        var result = _discovery.Discover(_pluginsRoot);
        lock (_sync)
        {
            _plugins = result.Plugins;
            _issues = result.Issues;
        }
        return result;
    }

    public IReadOnlyList<PluginDescriptor> GetPlugins()
    {
        lock (_sync)
            return _plugins.ToArray();
    }

    public IReadOnlyList<PluginDiscoveryIssue> GetIssues()
    {
        lock (_sync)
            return _issues.ToArray();
    }

    public IReadOnlyList<PluginPermission> GetGrantedPermissions(string pluginId) =>
        _grants.GetGrantedPermissions(pluginId);

    public bool SetPermission(string pluginId, PluginPermission permission, bool granted)
    {
        PluginDescriptor plugin;
        lock (_sync)
            plugin = _plugins.FirstOrDefault(item => item.Manifest.Id == pluginId)
                ?? throw new KeyNotFoundException("The selected plugin is no longer available.");

        if (!plugin.RequestedPermissions.Contains(permission))
            throw new InvalidOperationException("A plugin can only receive permissions declared in its manifest.");

        if (granted)
            return _grants.Grant(pluginId, permission);

        var revoked = _grants.Revoke(pluginId, permission);
        if (revoked && permission == PluginPermission.UiPanel)
            _uiPanels?.Clear(pluginId);
        return revoked;
    }


    public Task InvokeUiActionAsync(
        string pluginId,
        string actionId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginId);
        ArgumentException.ThrowIfNullOrWhiteSpace(actionId);
        if (!_grants.IsGranted(pluginId, PluginPermission.UiPanel))
            throw new UnauthorizedAccessException("UiPanel permission is required.");
        var panel = _uiPanels?.Get(pluginId)
            ?? throw new InvalidOperationException("The plugin has not published a panel.");
        if (!panel.Actions.Any(action => string.Equals(action.Id, actionId, StringComparison.Ordinal)))
            throw new InvalidOperationException("The requested plugin panel action is not available.");
        return _workers.SendUiActionAsync(pluginId, actionId, cancellationToken).AsTask();
    }

    public Task InvokeUiControlChangedAsync(
        string pluginId,
        string controlId,
        string value,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginId);
        ArgumentException.ThrowIfNullOrWhiteSpace(controlId);
        ArgumentNullException.ThrowIfNull(value);
        if (!_grants.IsGranted(pluginId, PluginPermission.UiPanel))
            throw new UnauthorizedAccessException("UiPanel permission is required.");
        if (_uiPanels is null || !_uiPanels.IsControlValueValid(pluginId, controlId, value))
            throw new InvalidOperationException("The plugin UI control or its value is not available.");
        return _workers.SendUiControlChangedAsync(pluginId, controlId, value, cancellationToken).AsTask();
    }

    public PluginWorkerStatus? GetWorkerStatus(string pluginId) => _workers.GetStatus(pluginId);

    public IReadOnlyList<PluginWorkerStatus> GetWorkerStatuses() => _workers.GetStatuses();

    public async Task<PluginWorkerStatus> StartAsync(string pluginId, CancellationToken cancellationToken = default)
    {
        PluginDescriptor plugin;
        lock (_sync)
            plugin = _plugins.FirstOrDefault(item => item.Manifest.Id == pluginId)
                ?? throw new KeyNotFoundException("The selected plugin is no longer available.");

        var missing = plugin.RequestedPermissions
            .Where(permission => !_grants.IsGranted(pluginId, permission))
            .ToArray();
        if (missing.Length > 0)
            throw new InvalidOperationException(
                "Approve every requested permission before starting this plugin: " +
                string.Join(", ", missing));

        return await _workers.StartAsync(plugin, cancellationToken).ConfigureAwait(false);
    }

    public Task StopAsync(string pluginId, CancellationToken cancellationToken = default) =>
        _workers.StopAsync(pluginId, cancellationToken);
}
