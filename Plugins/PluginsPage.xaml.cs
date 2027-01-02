using System.Windows;
using System.Windows.Controls;
using SilkroadBot.Application.Plugins;
using SilkroadBot.Application.Plugins.Runtime;

namespace SilkroadBot.Plugins;

public partial class PluginsPage : UserControl
{
    private PluginManagementService? _manager;
    private PluginDescriptor? _selectedPlugin;
    private bool _updatingPermissions;

    public PluginsPage()
    {
        InitializeComponent();
        IsEnabled = false;
    }

    public void Initialize(PluginManagementService manager)
    {
        _manager = manager ?? throw new ArgumentNullException(nameof(manager));
        _manager.WorkerStatusChanged += Manager_WorkerStatusChanged;
        Unloaded += PluginsPage_Unloaded;
        PluginsFolderText.Text = manager.PluginsRoot;
        RefreshPlugins();
        IsEnabled = true;
    }

    private void PluginsPage_Unloaded(object sender, RoutedEventArgs e)
    {
        if (_manager is not null)
            _manager.WorkerStatusChanged -= Manager_WorkerStatusChanged;
        Unloaded -= PluginsPage_Unloaded;
    }

    private void Manager_WorkerStatusChanged(PluginWorkerStatus status)
    {
        _ = Dispatcher.BeginInvoke(() =>
        {
            if (_selectedPlugin?.Manifest.Id == status.PluginId)
                ShowSelectedPlugin();
            if (PluginsGrid.ItemsSource is IEnumerable<PluginRow> rows)
                PluginsGrid.ItemsSource = rows.Select(row => row.Id == status.PluginId
                    ? row with { State = status.State.ToString() }
                    : row).ToArray();
        });
    }

    private void RefreshPlugins()
    {
        if (_manager is null)
            return;

        var result = _manager.Refresh();
        PluginsGrid.ItemsSource = result.Plugins.Select(plugin => new PluginRow(
            plugin.Manifest.Id,
            plugin.Manifest.Name,
            plugin.Manifest.Version,
            _manager.GetWorkerStatus(plugin.Manifest.Id)?.State.ToString() ?? "Stopped")).ToArray();

        DiscoveryIssuesText.Text = result.Issues.Count == 0
            ? $"{result.Plugins.Count} plugin(s) discovered. No plugin code was executed."
            : string.Join(Environment.NewLine, result.Issues.Select(issue => $"{issue.Location}: {issue.Message}"));

        if (_selectedPlugin is not null)
            _selectedPlugin = result.Plugins.FirstOrDefault(item => item.Manifest.Id == _selectedPlugin.Manifest.Id);
        if (_selectedPlugin is null && result.Plugins.Count > 0)
            _selectedPlugin = result.Plugins[0];

        PluginsGrid.SelectedItem = _selectedPlugin is null
            ? null
            : ((IEnumerable<PluginRow>)PluginsGrid.ItemsSource).FirstOrDefault(row => row.Id == _selectedPlugin.Manifest.Id);
        ShowSelectedPlugin();
    }

    private void PluginsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_manager is null || PluginsGrid.SelectedItem is not PluginRow row)
            return;

        _selectedPlugin = _manager.GetPlugins().FirstOrDefault(item => item.Manifest.Id == row.Id);
        ShowSelectedPlugin();
    }

    private void ShowSelectedPlugin()
    {
        PermissionsPanel.Children.Clear();
        if (_manager is null || _selectedPlugin is null)
        {
            SelectedPluginNameText.Text = "Select a plugin";
            SelectedPluginIdText.Text = string.Empty;
            PluginStatusText.Text = "No plugin selected.";
            StartPluginButton.IsEnabled = false;
            StopPluginButton.IsEnabled = false;
            return;
        }

        var plugin = _selectedPlugin;
        SelectedPluginNameText.Text = $"{plugin.Manifest.Name}  v{plugin.Manifest.Version}";
        SelectedPluginIdText.Text = plugin.Manifest.Id;
        var granted = _manager.GetGrantedPermissions(plugin.Manifest.Id).ToHashSet();
        if (plugin.RequestedPermissions.Count == 0)
        {
            PermissionsPanel.Children.Add(new TextBlock
            {
                Text = "This plugin requests no host capabilities.",
                TextWrapping = TextWrapping.Wrap,
                Foreground = System.Windows.Media.Brushes.Gray
            });
        }

        foreach (var permission in plugin.RequestedPermissions)
        {
            var checkBox = new CheckBox
            {
                Content = $"{PermissionLabel(permission)}  ({permission})",
                IsChecked = granted.Contains(permission),
                Margin = new Thickness(0, 5, 0, 5),
                Tag = permission
            };
            checkBox.Checked += PermissionCheckBox_Changed;
            checkBox.Unchecked += PermissionCheckBox_Changed;
            PermissionsPanel.Children.Add(checkBox);
        }

        var status = _manager.GetWorkerStatus(plugin.Manifest.Id);
        PluginStatusText.Text = status is null
            ? "Worker stopped. Permissions are not automatically granted."
            : $"Worker: {status.State}" + (status.ErrorCode is null ? string.Empty : $" ({status.ErrorCode})");
        StartPluginButton.IsEnabled = status?.State is not (PluginWorkerState.Starting or PluginWorkerState.Ready or PluginWorkerState.Stopping);
        StopPluginButton.IsEnabled = status?.State is PluginWorkerState.Starting or PluginWorkerState.Ready or PluginWorkerState.Stopping;
    }

    private void PermissionCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (_updatingPermissions || _manager is null || _selectedPlugin is null ||
            sender is not CheckBox checkBox || checkBox.Tag is not PluginPermission permission)
            return;

        try
        {
            _manager.SetPermission(_selectedPlugin.Manifest.Id, permission, checkBox.IsChecked == true);
            PluginStatusText.Text = "Permission choice updated for this application session.";
        }
        catch (Exception exception)
        {
            MessageBox.Show(exception.Message, "Plugin permission", MessageBoxButton.OK, MessageBoxImage.Warning);
            ShowSelectedPlugin();
        }
    }

    private async void StartPluginButton_Click(object sender, RoutedEventArgs e)
    {
        if (_manager is null || _selectedPlugin is null)
            return;

        StartPluginButton.IsEnabled = false;
        try
        {
            var status = await _manager.StartAsync(_selectedPlugin.Manifest.Id);
            PluginStatusText.Text = $"Worker: {status.State}. Ready means the Python handshake succeeded; it does not mean the game is connected.";
            RefreshPlugins();
        }
        catch (Exception exception)
        {
            PluginStatusText.Text = "Could not start plugin: " + exception.Message;
            MessageBox.Show(exception.Message, "Plugin start", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            ShowSelectedPlugin();
        }
    }

    private async void StopPluginButton_Click(object sender, RoutedEventArgs e)
    {
        if (_manager is null || _selectedPlugin is null)
            return;

        StopPluginButton.IsEnabled = false;
        try
        {
            await _manager.StopAsync(_selectedPlugin.Manifest.Id);
            RefreshPlugins();
        }
        catch (Exception exception)
        {
            PluginStatusText.Text = "Could not stop plugin: " + exception.Message;
        }
        finally
        {
            ShowSelectedPlugin();
        }
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e) => RefreshPlugins();

    private static string PermissionLabel(PluginPermission permission) => permission switch
    {
        PluginPermission.CharacterRead => "Read current character/session",
        PluginPermission.SkillsRead => "Read learned skills",
        PluginPermission.InventoryRead => "Read inventory (not yet available)",
        PluginPermission.PartyRead => "Read party (not yet available)",
        PluginPermission.UiPanel => "Add a plugin UI panel (not yet available)",
        PluginPermission.PluginStorage => "Use plugin storage (not yet available)",
        _ => permission.ToString()
    };

    private sealed record PluginRow(string Id, string Name, string Version, string State);
}
