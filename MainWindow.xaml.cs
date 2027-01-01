
using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using SilkroadBot.Application.Services;
using SilkroadBot.Application.Connections;
using SilkroadBot.Domain.Connections.Adapters;

namespace SilkroadBot;

public partial class MainWindow : Window
{
    private readonly CharacterService _characterService;
    private readonly GameServerService _gameServerService;
    private readonly ConnectionService _connectionService;
    private readonly GameClientService _gameClientService;
    private readonly ClientManagerService _clientManagerService;

    private bool _isBotRunning;
    private bool _isLightTheme = true;
    private bool _isLoadingServers;
    private bool _isTestingConnection;

    public MainWindow(
        CharacterService characterService,
        GameServerService gameServerService,
        ConnectionService connectionService,
        GameClientService gameClientService,
        ClientManagerService clientManagerService)
    {
        InitializeComponent();

        _characterService = characterService;
        _gameServerService = gameServerService;
        _connectionService = connectionService;
        _gameClientService = gameClientService;
        _clientManagerService = clientManagerService;

        ApplyTheme(MainRoot);

        Background = Brushes.White;
        AppearanceButton.Content = "☾  Dark Mode";

        AddLog("Application started");
    }

    // ==========================================
    // NAVIGATION
    // ==========================================

    private async void NavigationButton_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (sender is not Button button)
            return;

        string page = button.Tag?.ToString() ?? "Dashboard";

        HeaderTitle.Text = page;

        if (page == "Dashboard")
        {
            HeaderSubtitle.Text = "Manage your Silkroad automation";

            DashboardContent.Visibility = Visibility.Visible;
            PageContent.Visibility = Visibility.Collapsed;
        }
        else
        {
            HeaderSubtitle.Text = $"Silkroad Bot / {page}";

            DashboardContent.Visibility = Visibility.Collapsed;
            PageContent.Visibility = Visibility.Visible;

            bool isCharactersPage = page == "Characters";
            bool isConnectionPage = page == "Connection";
            bool isClientManagerPage = page == "Clients";

            CharactersPage.Visibility = isCharactersPage
                ? Visibility.Visible
                : Visibility.Collapsed;

            GameServersPage.Visibility = isConnectionPage
                ? Visibility.Visible
                : Visibility.Collapsed;

            ClientManagerPage.Visibility = isClientManagerPage
                ? Visibility.Visible
                : Visibility.Collapsed;

            PlaceholderPage.Visibility =
                !isCharactersPage && !isConnectionPage && !isClientManagerPage
                    ? Visibility.Visible
                    : Visibility.Collapsed;

            PageTitle.Text = page;
            PageDescription.Text = GetPageDescription(page);

            if (isCharactersPage)
                await LoadCharactersAsync();

            if (isConnectionPage)
            {
                await LoadServersAsync();
                LoadConnectionClientProfiles();
            }

            if (isClientManagerPage)
                RefreshClientInstances();
        }

        AddLog($"Opened {page} page");
    }

    private string GetPageDescription(string page)
    {
        return page switch
        {
            "Connection" => "Manage your game servers.",
            "Clients" => "Manage saved Silkroad client installations and running instances.",
            "Training" => "Configure training areas and automation.",
            "Skills" => "Manage character skills and combat settings.",
            "Inventory" => "Manage inventory and item filters.",
            "Party" => "Manage party settings.",
            "Pets" => "Manage your pets.",
            "Scripts" => "Create and manage automation scripts.",
            "Settings" => "Configure Silkroad Bot application settings.",
            _ => "This section is under development."
        };
    }

    // ==========================================
    // CONNECTION TEST
    // ==========================================

    private async void TestConnectionButton_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (_isTestingConnection)
            return;

        if (ConnectionClientComboBox.SelectedItem is not ClientInstance profile ||
            !TryResolveServerProfile(profile.ServerProfile, out var serverName, out var clientVersion))
        {
            ConnectionTestStatusText.Text = "Status: Select a client with a valid server profile";
            ConnectionTestStatusText.Foreground = Brushes.OrangeRed;
            AddLog("TCP test skipped: no valid saved client/server profile selected");
            return;
        }

        var adapter = _connectionService.FindAdapter(serverName, clientVersion);
        if (adapter is null)
        {
            ConnectionTestStatusText.Text = $"Status: No adapter for {serverName} {clientVersion}";
            ConnectionTestStatusText.Foreground = Brushes.OrangeRed;
            AddLog($"No server adapter registered for {serverName} {clientVersion}");
            return;
        }

        _isTestingConnection = true;
        TestConnectionButton.IsEnabled = false;
        TestConnectionButton.Content = "TESTING...";
        ConnectionTestStatusText.Text = $"Status: Testing {adapter.ServerName} TCP endpoint...";
        ConnectionTestStatusText.Foreground = GetTextBrush();
        AddLog($"Testing {adapter.ServerName} TCP endpoint {adapter.Host}:{adapter.Port}");

        try
        {
            bool connected = await _connectionService.TestTcpConnectionAsync(
                adapter.ServerName,
                adapter.ClientVersion,
                5000);

            if (connected)
            {
                ConnectionTestStatusText.Text = $"Status: TCP Reachable - {adapter.Host}:{adapter.Port}";
                ConnectionTestStatusText.Foreground = Brushes.Green;
                AddLog($"{adapter.ServerName} TCP endpoint is reachable");
            }
            else
            {
                ConnectionTestStatusText.Text = $"Status: TCP Unreachable - {adapter.Host}:{adapter.Port}";
                ConnectionTestStatusText.Foreground = Brushes.OrangeRed;
                AddLog($"{adapter.ServerName} TCP endpoint did not respond within the timeout");
            }
        }
        catch (Exception ex)
        {
            ConnectionTestStatusText.Text = "Status: TCP test error";
            ConnectionTestStatusText.Foreground = Brushes.OrangeRed;
            AddLog($"TCP test error: {ex.Message}");
        }
        finally
        {
            _isTestingConnection = false;
            TestConnectionButton.IsEnabled = true;
            TestConnectionButton.Content = "TEST CONNECTION";
        }
    }

    // ==========================================
    // GAME CLIENT DETECTION AND VERIFICATION
    // ==========================================

    private void DetectGameClientButton_Click(
        object sender,
        RoutedEventArgs e)
    {
        DetectGameClientButton.IsEnabled = false;
        DetectGameClientButton.Content = "DETECTING...";

        try
        {
            if (ConnectionClientComboBox.SelectedItem is not ClientInstance selectedProfile)
            {
                GameClientStatusText.Text = "Status: Select a saved client profile";
                GameClientStatusText.Foreground = Brushes.OrangeRed;
                AddLog("Client detection requires a saved profile selection");
                MessageBox.Show(
                    "Open Clients and save a game client profile, then select it here.",
                    "Select Game Client",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            AddLog($"Searching for selected client profile: {selectedProfile.Name}");

            var client = _gameClientService.FindRunningClients()
                .FirstOrDefault(running =>
                    PathsEqual(running.ExecutablePath, selectedProfile.ExecutablePath));

            if (client is null)
            {
                GameClientStatusText.Text = "Status: Selected client is not running";
                GameClientStatusText.Foreground = Brushes.OrangeRed;
                GameClientProcessIdText.Text = "Process ID: -";
                GameClientPathText.Text = $"Executable: {selectedProfile.ExecutablePath}";
                GameClientStartTimeText.Text = "Started: -";
                AddLog($"Selected client is not running: {selectedProfile.Name}");
                MessageBox.Show(
                    $"The selected profile '{selectedProfile.Name}' is not running.\n\n" +
                    "Start that exact game client and detect it again.",
                    "Game Client Detection",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            GameClientProcessIdText.Text = $"Process ID: {client.ProcessId}";
            GameClientPathText.Text = $"Executable: {client.ExecutablePath}";
            GameClientStartTimeText.Text = $"Started: {client.StartTime:yyyy-MM-dd HH:mm:ss}";
            AddLog($"Selected game client detected (PID: {client.ProcessId})");

            if (!TryResolveServerProfile(selectedProfile.ServerProfile, out var serverName, out var clientVersion))
            {
                GameClientStatusText.Text = "Status: Server profile is not recognized";
                GameClientStatusText.Foreground = Brushes.OrangeRed;
                AddLog($"Unrecognized server profile: {selectedProfile.ServerProfile}");
                MessageBox.Show(
                    "The selected client profile must contain a supported server and version, " +
                    "for example: DuckRoad 1.611.",
                    "Client Profile",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            var adapter = _connectionService.FindAdapter(serverName, clientVersion);
            if (adapter is null)
            {
                GameClientStatusText.Text = "Status: Unsupported Server";
                GameClientStatusText.Foreground = Brushes.OrangeRed;
                AddLog($"No adapter for {serverName} {clientVersion}");
                MessageBox.Show(
                    $"No compatible adapter is registered for {serverName} {clientVersion}.",
                    "Client Compatibility",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            bool isVerified = _gameClientService.MatchesAdapter(client, adapter);
            if (isVerified)
            {
                GameClientStatusText.Text =
                    $"Status: Verified - {adapter.ServerName} {adapter.ClientVersion}";
                GameClientStatusText.Foreground = Brushes.Green;
                GameClientStartTimeText.Text =
                    $"Started: {client.StartTime:yyyy-MM-dd HH:mm:ss}\n" +
                    $"Client Version: {adapter.ClientVersion}\nSHA256: Verified";
                AddLog($"Client verified for {adapter.ServerName} {adapter.ClientVersion}");
            }
            else
            {
                GameClientStatusText.Text = "Status: Client Version Mismatch";
                GameClientStatusText.Foreground = Brushes.OrangeRed;
                GameClientStartTimeText.Text =
                    $"Started: {client.StartTime:yyyy-MM-dd HH:mm:ss}\n" +
                    "Client Version: Unverified\nSHA256: Mismatch";
                AddLog($"Client fingerprint mismatch for {selectedProfile.Name}");
                MessageBox.Show(
                    "The selected game process is running, but its SHA256 fingerprint " +
                    "does not match the registered adapter. It will not be marked compatible.",
                    "Client Verification Failed",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }
        catch (Exception ex)
        {
            GameClientStatusText.Text = "Status: Detection Error";
            GameClientStatusText.Foreground = Brushes.OrangeRed;
            AddLog($"Game client detection error: {ex.Message}");
            MessageBox.Show(
                $"Could not detect or verify game client:\n\n{ex.Message}",
                "Game Client Detection",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            DetectGameClientButton.IsEnabled = true;
            DetectGameClientButton.Content = "DETECT GAME CLIENT";
        }
    }

    private void LoadConnectionClientProfiles()
    {
        try
        {
            var selectedId = ConnectionClientComboBox.SelectedValue is Guid id ? id : (Guid?)null;
            var profiles = _clientManagerService.GetInstances();
            ConnectionClientComboBox.ItemsSource = profiles;

            if (selectedId.HasValue)
                ConnectionClientComboBox.SelectedValue = selectedId.Value;

            if (ConnectionClientComboBox.SelectedIndex < 0 && profiles.Count > 0)
                ConnectionClientComboBox.SelectedIndex = 0;

            if (profiles.Count == 0)
            {
                GameClientStatusText.Text = "Status: No saved client profiles";
                GameClientStatusText.Foreground = Brushes.OrangeRed;
            }
        }
        catch (Exception ex)
        {
            GameClientStatusText.Text = "Status: Could not load client profiles";
            GameClientStatusText.Foreground = Brushes.OrangeRed;
            AddLog($"Could not load connection client profiles: {ex.Message}");
        }
    }

    private void ConnectionClientComboBox_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        if (ConnectionClientComboBox.SelectedItem is ClientInstance profile)
        {
            GameClientStatusText.Text = $"Status: Selected - {profile.Name}";
            GameClientStatusText.Foreground = GetTextBrush();
            GameClientProcessIdText.Text = "Process ID: -";
            GameClientPathText.Text = $"Executable: {profile.ExecutablePath}";
            GameClientStartTimeText.Text = $"Server Profile: {profile.ServerProfile}";

            if (TryResolveServerProfile(profile.ServerProfile, out var serverName, out var clientVersion) &&
                _connectionService.FindAdapter(serverName, clientVersion) is IServerAdapter adapter)
            {
                ConnectionServerText.Text = $"Server: {adapter.ServerName} | Client: {adapter.ClientVersion}";
                ConnectionEndpointText.Text = $"Endpoint: {adapter.Host}:{adapter.Port}";
                ConnectionTestStatusText.Text = "Status: Not tested";
                ConnectionTestStatusText.Foreground = GetTextBrush();
            }
            else
            {
                ConnectionServerText.Text = $"Server Profile: {profile.ServerProfile}";
                ConnectionEndpointText.Text = "Endpoint: No compatible adapter registered";
                ConnectionTestStatusText.Text = "Status: Unsupported server profile";
                ConnectionTestStatusText.Foreground = Brushes.OrangeRed;
            }

            ConnectionLoginStatusText.Text = "Login: Not implemented";
            ConnectionLoginStatusText.Foreground = GetTextBrush();
        }
    }

    private static bool TryResolveServerProfile(
        string? serverProfile,
        out string serverName,
        out string clientVersion)
    {
        serverName = string.Empty;
        clientVersion = string.Empty;

        if (string.IsNullOrWhiteSpace(serverProfile))
            return false;

        var value = serverProfile.Trim();
        var separator = value.LastIndexOf(' ');
        if (separator <= 0 || separator == value.Length - 1)
            return false;

        serverName = value[..separator].Trim();
        clientVersion = value[(separator + 1)..].Trim();
        return !string.IsNullOrWhiteSpace(serverName) &&
               !string.IsNullOrWhiteSpace(clientVersion);
    }

    private async Task LoadServersAsync()
    {
        try
        {
            Guid? selectedServerId =
                (GameServersDataGrid.SelectedItem as GameServerRow)?.Id;

            _isLoadingServers = true;

            var servers = await _gameServerService.GetServersAsync();

            var rows = servers.Select(server => new GameServerRow
            {
                Id = server.Id,
                Name = server.Name,
                Version = server.Version,
                Locale = server.Locale,
                Status = server.IsEnabled ? "Enabled" : "Disabled",
                CreatedAt = server.CreatedAt.ToString("yyyy-MM-dd"),
                IsEnabled = server.IsEnabled
            }).ToList();

            GameServersDataGrid.ItemsSource = rows;

            ServersCountText.Text = $"{rows.Count} Servers";

            if (selectedServerId.HasValue)
            {
                GameServersDataGrid.SelectedItem =
                    rows.FirstOrDefault(x => x.Id == selectedServerId.Value);
            }

            AddLog($"Loaded {rows.Count} game servers");
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Could not load game servers:\n\n{ex.Message}",
                "Silkroad Bot",
                MessageBoxButton.OK,
                MessageBoxImage.Error);

            AddLog("Failed to load game servers");
        }
        finally
        {
            _isLoadingServers = false;
        }
    }

    private async void AddServerButton_Click(
        object sender,
        RoutedEventArgs e)
    {
        string name = ServerNameTextBox.Text.Trim();
        string version = ServerVersionTextBox.Text.Trim();
        string locale = ServerLocaleTextBox.Text.Trim();

        if (string.IsNullOrWhiteSpace(name))
        {
            MessageBox.Show(
                "Please enter the server name.",
                "Silkroad Bot",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);

            ServerNameTextBox.Focus();
            return;
        }

        if (string.IsNullOrWhiteSpace(version))
        {
            MessageBox.Show(
                "Please enter the game version.",
                "Silkroad Bot",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);

            ServerVersionTextBox.Focus();
            return;
        }

        if (string.IsNullOrWhiteSpace(locale))
        {
            MessageBox.Show(
                "Please enter the server locale.",
                "Silkroad Bot",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);

            ServerLocaleTextBox.Focus();
            return;
        }

        try
        {
            await _gameServerService.CreateServerAsync(
                name,
                version,
                locale);

            ClearServerForm();

            await LoadServersAsync();
            await LoadCharactersAsync();

            AddLog($"Game server {name} added successfully");

            MessageBox.Show(
                "Game server added successfully.",
                "Silkroad Bot",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Could not add game server:\n\n{ex.Message}",
                "Silkroad Bot",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private async void RefreshServersButton_Click(
        object sender,
        RoutedEventArgs e)
    {
        await LoadServersAsync();
        await LoadCharactersAsync();

        AddLog("Game server list refreshed");
    }

    private void GameServersDataGrid_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        if (_isLoadingServers)
            return;

        if (GameServersDataGrid.SelectedItem is not GameServerRow selected)
            return;

        ServerNameTextBox.Text = selected.Name;
        ServerVersionTextBox.Text = selected.Version;
        ServerLocaleTextBox.Text = selected.Locale;
    }

    private async void RenameServerButton_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (GameServersDataGrid.SelectedItem is not GameServerRow selected)
        {
            ShowSelectServerMessage();
            return;
        }

        string newName = ServerNameTextBox.Text.Trim();

        if (string.IsNullOrWhiteSpace(newName))
        {
            MessageBox.Show(
                "Please enter the new server name.",
                "Silkroad Bot",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);

            ServerNameTextBox.Focus();
            return;
        }

        try
        {
            await _gameServerService.RenameServerAsync(
                selected.Id,
                newName);

            await LoadServersAsync();
            await LoadCharactersAsync();

            AddLog($"Server renamed to {newName}");

            MessageBox.Show(
                "Server name updated successfully.",
                "Silkroad Bot",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Could not rename server:\n\n{ex.Message}",
                "Silkroad Bot",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private async void EnableServerButton_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (GameServersDataGrid.SelectedItem is not GameServerRow selected)
        {
            ShowSelectServerMessage();
            return;
        }

        try
        {
            await _gameServerService.EnableServerAsync(selected.Id);

            await LoadServersAsync();
            await LoadCharactersAsync();

            AddLog($"Server {selected.Name} enabled");
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Could not enable server:\n\n{ex.Message}",
                "Silkroad Bot",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private async void DisableServerButton_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (GameServersDataGrid.SelectedItem is not GameServerRow selected)
        {
            ShowSelectServerMessage();
            return;
        }

        try
        {
            await _gameServerService.DisableServerAsync(selected.Id);

            await LoadServersAsync();
            await LoadCharactersAsync();

            AddLog($"Server {selected.Name} disabled");
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Could not disable server:\n\n{ex.Message}",
                "Silkroad Bot",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private async void DeleteServerButton_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (GameServersDataGrid.SelectedItem is not GameServerRow selected)
        {
            ShowSelectServerMessage();
            return;
        }

        var result = MessageBox.Show(
            $"Are you sure you want to delete '{selected.Name}'?",
            "Confirm Delete",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (result != MessageBoxResult.Yes)
            return;

        try
        {
            await _gameServerService.DeleteServerAsync(selected.Id);

            ClearServerForm();

            await LoadServersAsync();
            await LoadCharactersAsync();

            AddLog($"Server {selected.Name} deleted");

            MessageBox.Show(
                "Game server deleted successfully.",
                "Silkroad Bot",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Could not delete server:\n\n{ex.Message}\n\n" +
                "If this server has saved characters, delete those characters first.",
                "Silkroad Bot",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void ClearServerForm()
    {
        ServerNameTextBox.Clear();
        ServerVersionTextBox.Clear();
        ServerLocaleTextBox.Text = "Global";

        GameServersDataGrid.SelectedItem = null;
    }

    private static void ShowSelectServerMessage()
    {
        MessageBox.Show(
            "Please select a server first.",
            "Silkroad Bot",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
    }

    // ==========================================
    // CHARACTER MANAGEMENT
    // ==========================================

    private async Task LoadCharactersAsync()
    {
        try
        {
            var servers = await _characterService.GetGameServersAsync();
            var characters = await _characterService.GetCharactersAsync();

            ServerComboBox.ItemsSource = servers
                .Where(server => server.IsEnabled)
                .ToList();

            var rows = characters.Select(character =>
            {
                var server = servers.FirstOrDefault(
                    item => item.Id == character.ServerId);

                return new CharacterRow
                {
                    Id = character.Id,
                    Name = character.Name,
                    ServerName = server?.Name ?? "Unknown",
                    Level = character.Level,
                    CreatedAt = character.CreatedAt.ToString("yyyy-MM-dd")
                };
            }).ToList();

            CharactersDataGrid.ItemsSource = rows;

            CharactersCountText.Text = $"{rows.Count} Characters";

            if (ServerComboBox.Items.Count > 0 &&
                ServerComboBox.SelectedIndex < 0)
            {
                ServerComboBox.SelectedIndex = 0;
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Could not load characters:\n\n{ex.Message}",
                "Silkroad Bot",
                MessageBoxButton.OK,
                MessageBoxImage.Error);

            AddLog("Failed to load characters");
        }
    }

    private async void AddCharacterButton_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (ServerComboBox.SelectedValue is not Guid serverId)
        {
            MessageBox.Show(
                "Please select a game server first.",
                "Silkroad Bot",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);

            return;
        }

        string name = CharacterNameTextBox.Text.Trim();

        if (string.IsNullOrWhiteSpace(name))
        {
            MessageBox.Show(
                "Please enter the character name.",
                "Silkroad Bot",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);

            CharacterNameTextBox.Focus();
            return;
        }

        if (!int.TryParse(
                CharacterLevelTextBox.Text,
                out int level) ||
            level < 1)
        {
            MessageBox.Show(
                "Please enter a valid character level.",
                "Silkroad Bot",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);

            CharacterLevelTextBox.Focus();
            return;
        }

        try
        {
            await _characterService.CreateCharacterAsync(
                serverId,
                name,
                level);

            CharacterNameTextBox.Clear();
            CharacterLevelTextBox.Text = "1";

            await LoadCharactersAsync();

            AddLog($"Character {name} added successfully");

            MessageBox.Show(
                "Character added successfully.",
                "Silkroad Bot",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Could not add character:\n\n{ex.Message}",
                "Silkroad Bot",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private async void DeleteCharacterButton_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (CharactersDataGrid.SelectedItem is not CharacterRow selected)
        {
            MessageBox.Show(
                "Please select a character first.",
                "Silkroad Bot",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);

            return;
        }

        var result = MessageBox.Show(
            $"Are you sure you want to delete '{selected.Name}'?",
            "Confirm Delete",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (result != MessageBoxResult.Yes)
            return;

        try
        {
            await _characterService.DeleteCharacterAsync(selected.Id);

            await LoadCharactersAsync();

            AddLog($"Character {selected.Name} deleted");
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Could not delete character:\n\n{ex.Message}",
                "Silkroad Bot",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private async void RefreshCharactersButton_Click(
        object sender,
        RoutedEventArgs e)
    {
        await LoadCharactersAsync();

        AddLog("Character list refreshed");
    }

    // ==========================================
    // CLIENT MANAGER
    // ==========================================

    private void BrowseClientButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Select Silkroad game client",
            Filter = "Silkroad client (sro_client.exe)|sro_client.exe|Executable files (*.exe)|*.exe",
            CheckFileExists = true,
            Multiselect = false
        };

        if (dialog.ShowDialog(this) == true)
        {
            ClientExecutablePathTextBox.Text = dialog.FileName;
            if (string.IsNullOrWhiteSpace(ClientNameTextBox.Text))
                ClientNameTextBox.Text = System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(dialog.FileName)) ?? "Silkroad Client";
            AddLog("Selected game client executable");
        }
    }

    private void SaveClientButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var selected = ClientInstancesDataGrid.SelectedItem as ClientInstanceRow;
            var saved = _clientManagerService.SaveInstance(new ClientInstance
            {
                Id = selected?.Id ?? Guid.NewGuid(),
                Name = ClientNameTextBox.Text,
                ExecutablePath = ClientExecutablePathTextBox.Text,
                Locale = ClientLocaleTextBox.Text,
                ServerProfile = ClientServerProfileTextBox.Text
            });

            RefreshClientInstances();
            var row = ((System.Collections.Generic.IEnumerable<ClientInstanceRow>)ClientInstancesDataGrid.ItemsSource!)
                .FirstOrDefault(x => x.Id == saved.Id);
            if (row is not null)
                ClientInstancesDataGrid.SelectedItem = row;

            AddLog($"Saved client profile: {saved.Name}");
            MessageBox.Show("Client profile saved. The game does not need to be running.",
                "Client Manager", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not save client profile:\n\n{ex.Message}",
                "Client Manager", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void RemoveClientButton_Click(object sender, RoutedEventArgs e)
    {
        if (ClientInstancesDataGrid.SelectedItem is not ClientInstanceRow selected)
        {
            MessageBox.Show("Select a saved client first.", "Client Manager",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var result = MessageBox.Show($"Remove the saved profile '{selected.Name}'?\nThe game files will not be deleted.",
            "Confirm Remove", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (result != MessageBoxResult.Yes)
            return;

        try
        {
            _clientManagerService.RemoveInstance(selected.Id);
            ClearClientEditor();
            RefreshClientInstances();
            AddLog($"Removed client profile: {selected.Name}");
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not remove client profile:\n\n{ex.Message}",
                "Client Manager", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void RefreshClientsButton_Click(object sender, RoutedEventArgs e)
    {
        RefreshClientInstances();
        AddLog("Saved clients and running game processes refreshed");
    }

    private void RefreshClientInstances()
    {
        try
        {
            var savedClients = _clientManagerService.GetInstances();
            var runningClients = _gameClientService.FindRunningClients();
            var rows = savedClients.Select(saved =>
            {
                var process = runningClients.FirstOrDefault(running =>
                    PathsEqual(running.ExecutablePath, saved.ExecutablePath));

                return new ClientInstanceRow
                {
                    Id = saved.Id,
                    Name = saved.Name,
                    Locale = saved.Locale,
                    ServerProfile = saved.ServerProfile,
                    ExecutablePath = saved.ExecutablePath,
                    ProcessStatus = process is null ? "Not running" : "Running",
                    ProcessId = process?.ProcessId.ToString() ?? "-"
                };
            }).ToList();

            // Also show running clients that have not yet been saved as profiles.
            foreach (var process in runningClients.Where(running =>
                !savedClients.Any(saved =>
                    PathsEqual(running.ExecutablePath, saved.ExecutablePath))))
            {
                rows.Add(new ClientInstanceRow
                {
                    Name = "Unregistered client",
                    Locale = "-",
                    ServerProfile = "-",
                    ExecutablePath = process.ExecutablePath,
                    ProcessStatus = "Running (not saved)",
                    ProcessId = process.ProcessId.ToString()
                });
            }

            ClientInstancesDataGrid.ItemsSource = rows;
            ClientInstancesCountText.Text =
                $"{savedClients.Count} saved profile(s) · {runningClients.Count} running process(es)";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not refresh client profiles:\n\n{ex.Message}",
                "Client Manager", MessageBoxButton.OK, MessageBoxImage.Error);
            AddLog("Client Manager refresh failed");
        }
    }

    private void ClientInstancesDataGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ClientInstancesDataGrid.SelectedItem is not ClientInstanceRow selected)
            return;

        if (selected.Id == Guid.Empty)
        {
            // Selecting a running but unregistered process prepares it for saving.
            var folderName = System.IO.Path.GetFileName(
                System.IO.Path.GetDirectoryName(selected.ExecutablePath));
            ClientNameTextBox.Text = string.IsNullOrWhiteSpace(folderName)
                ? "Silkroad Client"
                : folderName;
            ClientLocaleTextBox.Text = string.Empty;
            ClientServerProfileTextBox.Text = string.Empty;
            ClientExecutablePathTextBox.Text = selected.ExecutablePath;
            return;
        }

        ClientNameTextBox.Text = selected.Name;
        ClientLocaleTextBox.Text = selected.Locale;
        ClientServerProfileTextBox.Text = selected.ServerProfile;
        ClientExecutablePathTextBox.Text = selected.ExecutablePath;
    }

    private static bool PathsEqual(string? first, string? second)
    {
        if (string.IsNullOrWhiteSpace(first) || string.IsNullOrWhiteSpace(second))
            return false;

        try
        {
            return string.Equals(
                System.IO.Path.GetFullPath(first),
                System.IO.Path.GetFullPath(second),
                StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (
            ex is ArgumentException ||
            ex is System.IO.IOException ||
            ex is NotSupportedException ||
            ex is System.Security.SecurityException)
        {
            return false;
        }
    }

    private void ClearClientEditor()
    {
        ClientInstancesDataGrid.SelectedItem = null;
        ClientNameTextBox.Text = "DuckRoad";
        ClientLocaleTextBox.Text = "Global";
        ClientServerProfileTextBox.Text = "DuckRoad 1.611";
        ClientExecutablePathTextBox.Clear();
    }

    private sealed class ClientInstanceRow
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Locale { get; set; } = string.Empty;
        public string ServerProfile { get; set; } = string.Empty;
        public string ExecutablePath { get; set; } = string.Empty;
        public string ProcessStatus { get; set; } = string.Empty;
        public string ProcessId { get; set; } = "-";
    }

    // ==========================================
    // BOT CONTROL
    // ==========================================

    private void StartBotButton_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (_isBotRunning)
        {
            AddLog("Bot is already running");
            return;
        }

        _isBotRunning = true;

        BotStatusText.Text = "Ready";
        BotStatusText.Foreground = Brushes.LightGreen;

        AddLog("Start requested - game engine is not connected yet");

        MessageBox.Show(
            "The interface accepted the start request.\n\n" +
            "The actual game automation engine has not been connected yet.",
            "Silkroad Bot",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private void StopBotButton_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (!_isBotRunning)
        {
            AddLog("Bot is already stopped");
            return;
        }

        _isBotRunning = false;

        BotStatusText.Text = "Stopped";
        BotStatusText.Foreground = GetTextBrush();

        AddLog("Bot stopped");
    }

    // ==========================================
    // THEME
    // ==========================================

    private void AppearanceButton_Click(
        object sender,
        RoutedEventArgs e)
    {
        _isLightTheme = !_isLightTheme;

        ApplyTheme(MainRoot);

        Background = _isLightTheme
            ? Brushes.White
            : Brush("#111111");

        AppearanceButton.Content = _isLightTheme
            ? "☾  Dark Mode"
            : "☼  Light Mode";

        AddLog(_isLightTheme
            ? "Light theme selected"
            : "Dark theme selected");
    }

    private void ApplyTheme(DependencyObject parent)
    {
        if (parent is Border border)
        {
            bool isSidebar = border.Child is DockPanel;

            border.Background = _isLightTheme
                ? Brush(isSidebar ? "#F1F3F5" : "#FFFFFF")
                : Brush(isSidebar ? "#191919" : "#202020");

            border.BorderBrush = _isLightTheme
                ? Brush("#E5E7EB")
                : Brush("#303030");
        }

        if (parent is TextBlock textBlock)
        {
            if (textBlock == BotStatusText && _isBotRunning)
            {
                textBlock.Foreground = Brushes.LightGreen;
            }
            else if (textBlock == GameClientStatusText &&
                     textBlock.Text.StartsWith("Status: Verified"))
            {
                textBlock.Foreground = Brushes.Green;
            }
            else if (textBlock == GameClientStatusText &&
                     (textBlock.Text == "Status: Not Running" ||
                      textBlock.Text == "Status: Detection Error" ||
                      textBlock.Text == "Status: Unsupported Server" ||
                      textBlock.Text == "Status: Client Version Mismatch"))
            {
                textBlock.Foreground = Brushes.OrangeRed;
            }
            else
            {
                textBlock.Foreground = GetTextBrush(
                    textBlock.Text,
                    textBlock.Foreground);
            }
        }

        if (parent is Button button)
        {
            if (button == AppearanceButton)
            {
                button.Background = _isLightTheme
                    ? Brush("#E5E7EB")
                    : Brush("#292929");

                button.Foreground = GetTextBrush();
                button.BorderBrush = GetBorderBrush();
            }
            else if (button == TestConnectionButton ||
                     button == DetectGameClientButton)
            {
                button.Background = _isLightTheme
                    ? Brush("#1F2937")
                    : Brushes.White;

                button.Foreground = _isLightTheme
                    ? Brushes.White
                    : Brush("#111111");

                button.BorderBrush = Brushes.Transparent;
            }
            else if (button.Content?.ToString() == "START BOT" ||
                     button.Content?.ToString() == "ADD SERVER" ||
                     button.Content?.ToString() == "ADD CHARACTER")
            {
                button.Background = _isLightTheme
                    ? Brush("#1F2937")
                    : Brushes.White;

                button.Foreground = _isLightTheme
                    ? Brushes.White
                    : Brush("#111111");

                button.BorderBrush = Brushes.Transparent;
            }
            else if (button.Content?.ToString() == "STOP BOT")
            {
                button.Background = _isLightTheme
                    ? Brush("#E5E7EB")
                    : Brush("#303030");

                button.Foreground = GetTextBrush();
                button.BorderBrush = GetBorderBrush();
            }
            else if (button.Tag is not null)
            {
                button.Foreground = GetTextBrush();

                button.Background = button.Tag.ToString() == "Dashboard"
                    ? (_isLightTheme ? Brush("#DCE3EB") : Brush("#303030"))
                    : Brushes.Transparent;
            }
            else
            {
                button.Foreground = GetTextBrush();

                button.Background = _isLightTheme
                    ? Brush("#E5E7EB")
                    : Brush("#303030");

                button.BorderBrush = GetBorderBrush();
            }
        }

        if (parent is TextBox textBox)
        {
            textBox.Background = _isLightTheme
                ? Brush("#F1F3F5")
                : Brush("#292929");

            textBox.Foreground = GetTextBrush();
            textBox.BorderBrush = GetBorderBrush();
        }

        if (parent is ComboBox comboBox)
        {
            comboBox.Background = _isLightTheme
                ? Brushes.White
                : Brush("#292929");

            comboBox.Foreground = GetTextBrush();
        }

        if (parent is DataGrid dataGrid)
        {
            dataGrid.Background = _isLightTheme
                ? Brushes.White
                : Brush("#202020");

            dataGrid.Foreground = GetTextBrush();
            dataGrid.BorderBrush = GetBorderBrush();
            dataGrid.RowBackground = _isLightTheme
                ? Brushes.White
                : Brush("#202020");

            dataGrid.AlternatingRowBackground = _isLightTheme
                ? Brush("#F5F6F8")
                : Brush("#292929");
        }

        if (parent is Panel panel && panel == MainRoot)
        {
            panel.Background = _isLightTheme
                ? Brush("#F5F6F8")
                : Brush("#111111");
        }

        int count = 0;

        if (parent is Visual || parent is Visual3D)
            count = VisualTreeHelper.GetChildrenCount(parent);

        for (int i = 0; i < count; i++)
        {
            DependencyObject child =
                VisualTreeHelper.GetChild(parent, i);

            ApplyTheme(child);
        }
    }

    private SolidColorBrush GetTextBrush()
    {
        return _isLightTheme
            ? Brush("#1F2937")
            : Brushes.White;
    }

    private SolidColorBrush GetTextBrush(
        string? text,
        Brush? originalBrush)
    {
        if (text == "MAIN MENU" ||
            text == "BOT CONTROL CENTER" ||
            text == "Silkroad Bot v0.1")
        {
            return _isLightTheme
                ? Brush("#6B7280")
                : Brush("#888888");
        }

        if (originalBrush is SolidColorBrush original &&
            original.Color == Colors.LightGreen)
        {
            return Brushes.LightGreen;
        }

        return GetTextBrush();
    }

    private SolidColorBrush GetBorderBrush()
    {
        return _isLightTheme
            ? Brush("#D1D5DB")
            : Brush("#444444");
    }

    private static SolidColorBrush Brush(string hex)
    {
        return new SolidColorBrush(
            (Color)ColorConverter.ConvertFromString(hex));
    }

    private void AddLog(string message)
    {
        LatestActivityText.Text =
            $"●  {DateTime.Now:HH:mm:ss} - {message}";
    }

    // ==========================================
    // DATA GRID ROW MODELS
    // ==========================================

    private sealed class CharacterRow
    {
        public Guid Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public string ServerName { get; set; } = string.Empty;

        public int Level { get; set; }

        public string CreatedAt { get; set; } = string.Empty;
    }

    private sealed class GameServerRow
    {
        public Guid Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public string Version { get; set; } = string.Empty;

        public string Locale { get; set; } = string.Empty;

        public string Status { get; set; } = string.Empty;

        public string CreatedAt { get; set; } = string.Empty;

        public bool IsEnabled { get; set; }
    }
}
