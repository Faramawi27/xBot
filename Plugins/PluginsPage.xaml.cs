using System.Windows;
using System.Windows.Controls;
using SilkroadBot.Application.Plugins;
using SilkroadBot.Application.Plugins.Runtime;

namespace SilkroadBot.Plugins;

public partial class PluginsPage : UserControl
{
    private PluginManagementService? _manager;
    private PluginDescriptor? _selectedPlugin;

    public PluginsPage()
    {
        InitializeComponent();
        IsEnabled = false;
    }

    public void Initialize(PluginManagementService manager)
    {
        _manager = manager ?? throw new ArgumentNullException(nameof(manager));
        _manager.WorkerStatusChanged += Manager_WorkerStatusChanged;
        _manager.UiPanelChanged += Manager_UiPanelChanged;
        PluginsFolderText.Text = manager.PluginsRoot;
        RefreshPlugins();
        IsEnabled = true;
    }

    private void Manager_WorkerStatusChanged(PluginWorkerStatus status)
    {
        _ = Dispatcher.InvokeAsync(() =>
        {
            if (_selectedPlugin?.Manifest.Id == status.PluginId)
                ShowSelectedPlugin();
            if (PluginsGrid.ItemsSource is IEnumerable<PluginRow> rows)
                PluginsGrid.ItemsSource = rows.Select(row => row.Id == status.PluginId
                    ? row with { State = status.State.ToString() }
                    : row).ToArray();
        });
    }

    private void Manager_UiPanelChanged(PluginUiPanelSnapshot? panel)
    {
        _ = Dispatcher.InvokeAsync(RenderSelectedPluginPanel);
    }

    private void RenderSelectedPluginPanel()
    {
        PluginUiPanelHost.Children.Clear();
        PluginUiControlsHost.Children.Clear();
        if (_manager is null || _selectedPlugin is null)
            return;
        var panel = _manager.GetUiPanel(_selectedPlugin.Manifest.Id);
        if (panel is null)
        {
            PluginUiPanelHost.Children.Add(new TextBlock
            {
                Text = "No panel published. Grant ui.panel and call xbot.publish_panel() from the plugin.",
                TextWrapping = TextWrapping.Wrap,
                Foreground = System.Windows.Media.Brushes.Gray
            });
            return;
        }

        PluginUiPanelHost.Children.Add(new TextBlock
        {
            Text = panel.Title,
            FontSize = 16,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 6)
        });
        if (!string.IsNullOrWhiteSpace(panel.Description))
            PluginUiPanelHost.Children.Add(new TextBlock
            {
                Text = panel.Description,
                TextWrapping = TextWrapping.Wrap,
                Foreground = System.Windows.Media.Brushes.Gray,
                Margin = new Thickness(0, 0, 0, 8)
            });
        foreach (var item in panel.Items)
        {
            PluginUiPanelHost.Children.Add(new TextBlock
            {
                Text = item.Label,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 6, 0, 1)
            });
            PluginUiPanelHost.Children.Add(new TextBlock
            {
                Text = item.Value,
                TextWrapping = TextWrapping.Wrap
            });
        }
        foreach (var control in panel.Controls)
        {
            PluginUiControlsHost.Children.Add(new TextBlock
            {
                Text = control.Label,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 8, 0, 3)
            });

            if (control.Type == "text")
            {
                var input = new TextBox
                {
                    Text = control.Value,
                    Tag = new PluginUiControlTag(panel.PluginId, control.Id),
                    MinWidth = 120
                };
                input.LostFocus += PluginUiText_LostFocus;
                PluginUiControlsHost.Children.Add(input);
            }
            else if (control.Type == "toggle")
            {
                var toggle = new CheckBox
                {
                    IsChecked = control.Value == "true",
                    Tag = new PluginUiControlTag(panel.PluginId, control.Id),
                    Content = control.Value == "true" ? "Enabled" : "Disabled",
                    Margin = new Thickness(0, 2, 0, 2)
                };
                toggle.Checked += PluginUiToggle_Changed;
                toggle.Unchecked += PluginUiToggle_Changed;
                PluginUiControlsHost.Children.Add(toggle);
            }
            else if (control.Type == "select")
            {
                var selector = new ComboBox
                {
                    ItemsSource = control.Options,
                    SelectedItem = control.Value,
                    Tag = new PluginUiControlTag(panel.PluginId, control.Id),
                    MinWidth = 120
                };
                selector.SelectionChanged += PluginUiSelect_Changed;
                PluginUiControlsHost.Children.Add(selector);
            }
        }

        foreach (var action in panel.Actions)
        {
            var button = new Button
            {
                Content = action.Label,
                Tag = new PluginUiActionTag(panel.PluginId, action.Id),
                MinWidth = 90,
                Height = 32,
                Margin = new Thickness(0, 8, 8, 0),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            button.Click += PluginUiAction_Click;
            PluginUiPanelHost.Children.Add(button);
        }
    }

    private async void PluginUiText_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox input && input.Tag is PluginUiControlTag control)
            await SendPluginUiControlAsync(control, input.Text);
    }

    private async void PluginUiToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox toggle && toggle.Tag is PluginUiControlTag control)
        {
            toggle.Content = toggle.IsChecked == true ? "Enabled" : "Disabled";
            await SendPluginUiControlAsync(control, toggle.IsChecked == true ? "true" : "false");
        }
    }

    private async void PluginUiSelect_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ComboBox selector && selector.Tag is PluginUiControlTag control &&
            selector.SelectedItem is string value)
            await SendPluginUiControlAsync(control, value);
    }

    private async Task SendPluginUiControlAsync(PluginUiControlTag control, string value)
    {
        if (_manager is null)
            return;
        try
        {
            await _manager.InvokeUiControlChangedAsync(control.PluginId, control.ControlId, value);
            PluginStatusText.Text = $"Updated plugin control: {control.ControlId}";
        }
        catch (Exception exception)
        {
            PluginStatusText.Text = "Plugin control update failed: " + exception.Message;
        }
    }

    private async void PluginUiAction_Click(object sender, RoutedEventArgs e)
    {
        if (_manager is null || sender is not Button { Tag: PluginUiActionTag action })
            return;
        try
        {
            await _manager.InvokeUiActionAsync(action.PluginId, action.ActionId);
            PluginStatusText.Text = $"Sent plugin action: {action.ActionId}";
        }
        catch (Exception exception)
        {
            PluginStatusText.Text = "Plugin action failed: " + exception.Message;
        }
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
            : string.Join(Environment.NewLine, result.Issues.Select(issue => $"{issue.DirectoryName}: {issue.Message}"));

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
        RenderSelectedPluginPanel();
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
        if (_manager is null || _selectedPlugin is null ||
            sender is not CheckBox checkBox || checkBox.Tag is not PluginPermission permission)
            return;

        try
        {
            _manager.SetPermission(_selectedPlugin.Manifest.Id, permission, checkBox.IsChecked == true);
            PluginStatusText.Text = "Permission choice saved to the local xBot database.";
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
        PluginPermission.UiPanel => "Publish plugin panels and action buttons",
        PluginPermission.PluginStorage => "Use plugin storage (not yet available)",
        _ => permission.ToString()
    };

    private sealed record PluginRow(string Id, string Name, string Version, string State);
    private sealed record PluginUiActionTag(string PluginId, string ActionId);
    private sealed record PluginUiControlTag(string PluginId, string ControlId);
}
