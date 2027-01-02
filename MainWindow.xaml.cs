
using System;
using System.Linq;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using SilkroadBot.Application.Services;
using SilkroadBot.Application.Connections;
using SilkroadBot.Domain.Connections.Adapters;
using SilkroadBot.Application.Training;
using SilkroadBot.Application.Clients;
using SilkroadBot.Application.Plugins;
using SilkroadBot.Infrastructure.Connections;
using SilkroadBot.Application.Navigation;
using SilkroadBot.Domain.Navigation;
using SilkroadBot.Infrastructure.Navigation;

namespace SilkroadBot;

public partial class MainWindow : Window
{
    private readonly CharacterService _characterService;
    private readonly GameServerService _gameServerService;
    private readonly ConnectionService _connectionService;
    private readonly GameClientService _gameClientService;
    private readonly ClientManagerService _clientManagerService;
    private readonly GameClientSessionService _gameClientSessionService;
    private readonly VerifiedClientProcessSessionRegistry _verifiedClientSessions;
    private readonly ClientSessionTelemetryManager _clientSessionTelemetryManager;
    private readonly TrainingAreaService _trainingAreaService;
    private readonly PluginManagementService _pluginManagementService;
    private readonly ClientInstallationInspector _clientInstallationInspector;
    private readonly NavigationGraphFileReader _navigationGraphFileReader;
    private readonly SessionNavigationRoutePlanningService _sessionNavigationRoutePlanningService;
    private readonly NavigationPlanStateStore _navigationPlanStateStore;
    private NavigationGraph? _loadedNavigationGraph;
    private Guid? _editingTrainingAreaId;
    private readonly DispatcherTimer _sessionRefreshTimer;

    private bool _isBotRunning;
    private bool _isLightTheme = true;
    private bool _isLoadingServers;
    private bool _isTestingConnection;

    public MainWindow(
        CharacterService characterService,
        GameServerService gameServerService,
        ConnectionService connectionService,
        GameClientService gameClientService,
        ClientManagerService clientManagerService,
        GameClientSessionService gameClientSessionService,
        VerifiedClientProcessSessionRegistry verifiedClientSessions,
        CharacterSessionLifecycleCoordinator characterSessionLifecycleCoordinator,
        ClientSessionTelemetryManager clientSessionTelemetryManager,
        TrainingAreaService trainingAreaService,
        PluginManagementService pluginManagementService,
        ClientInstallationInspector clientInstallationInspector,
        NavigationGraphFileReader navigationGraphFileReader,
        SessionNavigationRoutePlanningService sessionNavigationRoutePlanningService,
        NavigationPlanStateStore navigationPlanStateStore)
    {
        InitializeComponent();

        _characterService = characterService;
        _gameServerService = gameServerService;
        _connectionService = connectionService;
        _gameClientService = gameClientService;
        _clientManagerService = clientManagerService;
        _gameClientSessionService = gameClientSessionService;
        _verifiedClientSessions = verifiedClientSessions;
        _clientSessionTelemetryManager = clientSessionTelemetryManager;
        _clientSessionTelemetryManager.StatusChanged += ClientTelemetryStatusChanged;
        Closing += (_, _) => _clientSessionTelemetryManager.StatusChanged -= ClientTelemetryStatusChanged;
        _ = characterSessionLifecycleCoordinator; // Keep process-session cleanup active for the window lifetime.
        _ = clientSessionTelemetryManager; // Keep per-process telemetry startup/shutdown active for the window lifetime.
        _trainingAreaService = trainingAreaService;
        _pluginManagementService = pluginManagementService;
        _clientInstallationInspector = clientInstallationInspector;
        _navigationGraphFileReader = navigationGraphFileReader;
        _sessionNavigationRoutePlanningService = sessionNavigationRoutePlanningService;
        _navigationPlanStateStore = navigationPlanStateStore;
        PluginsPage.Initialize(_pluginManagementService);

        _sessionRefreshTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(3)
        };
        _sessionRefreshTimer.Tick += (_, _) => RefreshGameClientSessionDisplay();
        Closing += (_, _) => _sessionRefreshTimer.Stop();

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
        if (page == "Connection")
            _sessionRefreshTimer.Start();
        else
            _sessionRefreshTimer.Stop();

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
            bool isTrainingPage = page == "Training";
            bool isNavigationPage = page == "Navigation";
            bool isProtectionPage = page == "Protection";
            bool isSkillsPage = page == "Skills";
            bool isPluginsPage = page == "Plugins";

            CharactersPage.Visibility = isCharactersPage
                ? Visibility.Visible
                : Visibility.Collapsed;

            GameServersPage.Visibility = isConnectionPage
                ? Visibility.Visible
                : Visibility.Collapsed;

            ClientManagerPage.Visibility = isClientManagerPage
                ? Visibility.Visible
                : Visibility.Collapsed;

            TrainingPage.Visibility = isTrainingPage
                ? Visibility.Visible
                : Visibility.Collapsed;

            NavigationPage.Visibility = isNavigationPage
                ? Visibility.Visible
                : Visibility.Collapsed;

            ProtectionPage.Visibility = isProtectionPage
                ? Visibility.Visible
                : Visibility.Collapsed;

            SkillsPage.Visibility = isSkillsPage
                ? Visibility.Visible
                : Visibility.Collapsed;

            PluginsPage.Visibility = isPluginsPage
                ? Visibility.Visible
                : Visibility.Collapsed;

            PlaceholderPage.Visibility =
                !isCharactersPage && !isConnectionPage && !isClientManagerPage && !isTrainingPage && !isNavigationPage && !isProtectionPage && !isSkillsPage && !isPluginsPage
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

            if (isTrainingPage)
                LoadTrainingSettings();

            if (isNavigationPage)
                RefreshNavigationSessions();

            if (isProtectionPage)
                LoadProtectionSettings();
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
            "Navigation" => "Import a navigation graph and plan a route from verified client position data.",
            "Skills" => "Manage character skills and combat settings.",
            "Inventory" => "Manage inventory and item filters.",
            "Party" => "Manage party settings.",
            "Pets" => "Manage your pets.",
            "Scripts" => "Create and manage automation scripts.",
            "Protection" => "Configure safety rules, emergency actions and character protection. Feature controls are being implemented.",
            "Item Filter" => "Define which dropped items should be shown, collected or ignored. Filter engine is not implemented yet.",
            "Plugins" => "Discover Python plugins, review their requested permissions, and manage worker processes.",
            "Logs" => "Review application events, diagnostics and troubleshooting information.",
            "Advanced" => "Access advanced automation, scheduling and runtime options. Controls are being implemented.",
            "Settings" => "Configure Silkroad Bot application settings.",
            _ => "This section is under development."
        };
    }

    // ==========================================
    // TRAINING SETTINGS
    // ==========================================

    private static string TrainingSettingsPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SilkroadBot", "training-settings.json");

    private void LoadTrainingSettings()
    {
        try
        {
            LoadTrainingAreas();
            var o = _trainingAreaService.GetOptions();
            TrainingDontWalkAroundCheckBox.IsChecked = o.DontWalkAround;
            TrainingTreasureBoxesCheckBox.IsChecked = o.UseTreasureBoxes;
            TrainingEventNpcsCheckBox.IsChecked = o.UseEventNpcs;
            TrainingEquipBetterItemsCheckBox.IsChecked = o.EquipBetterItems;
            TrainingSummonFlowersCheckBox.IsChecked = o.SummonFlowers;
            TrainingRepairHammerCheckBox.IsChecked = o.UseRepairHammer;
            TrainingBerserkPotionCheckBox.IsChecked = o.UseBerserkRegeneration;
            TrainingEnergyLifeCheckBox.IsChecked = o.UseEnergyOfLife;
            TrainingEnergyBerserkCheckBox.IsChecked = o.UseEnergyOfLifeForBerserk;
            TrainingReverseDeathCheckBox.IsChecked = o.ReverseOnDeath;
            TrainingReverseReturnCheckBox.IsChecked = o.ReverseAfterReturn;
            TrainingSummonScrollsCheckBox.IsChecked = o.UseSummonScrolls;
            TrainingWaitStrongCheckBox.IsChecked = o.WaitForStrongMonsters;
            TrainingSpeedDrugsCheckBox.IsChecked = o.UseSpeedDrugs;
            TrainingSpeedScriptOnlyCheckBox.IsChecked = o.SpeedDrugsOnlyInScript;
            TrainingCollisionEnabledCheckBox.IsChecked = o.EnableCollisionDetection;
            TrainingNavigateObstaclesCheckBox.IsChecked = o.NavigateAroundObstacles;
            TrainingNavigateDropsCheckBox.IsChecked = o.NavigateToDrops;
            TrainingDisableSamarkandCheckBox.IsChecked = o.DisableSamarkand;
            TrainingDisableAlexandriaCheckBox.IsChecked = o.DisableAlexandria;
            TrainingDisableGuideCheckBox.IsChecked = o.DisableGuideNpcs;
            TrainingIgnoreTeleportLevelCheckBox.IsChecked = o.IgnoreTeleportLevel;
            TrainingSkipTownScriptCheckBox.IsChecked = o.SkipTownScript;
            TrainingContinueTownScriptCheckBox.IsChecked = o.ContinueTownScript;
            TrainingReturnScriptFailCheckBox.IsChecked = o.ReturnWhenScriptCannotContinue;
            TrainingAvoidStatueCheckBox.IsChecked = o.AvoidStatueOfJustice;
            TrainingGoBackStuckCheckBox.IsChecked = o.GoBackCoordinateWhenStuck;
            TrainingReturnStuckCheckBox.IsChecked = o.ReturnWhenStuck;
            TrainingRidePetCheckBox.IsChecked = o.RideFellowPet;
            TrainingRemountCavesCheckBox.IsChecked = o.RemountInCaves;
            TrainingNpcRecallCheckBox.IsChecked = o.UseNpcTeleportForRecall;
            TrainingNpcDeathCheckBox.IsChecked = o.UseNpcTeleportForDeath;
            TrainingScriptDelayTextBox.Text = o.ScriptWalkDelayMs.ToString();
            TrainingStuckBackTextBox.Text = o.GoBackWhenStuckSeconds.ToString();
            TrainingStuckReturnTextBox.Text = o.ReturnWhenStuckSeconds.ToString();

            if (File.Exists(TrainingSettingsPath))
            {
                var legacy = JsonSerializer.Deserialize<LegacyTrainingSettings>(File.ReadAllText(TrainingSettingsPath));
                if (legacy is not null)
                {
                    TrainingHpThresholdTextBox.Text = legacy.HpThreshold.ToString();
                    TrainingMpThresholdTextBox.Text = legacy.MpThreshold.ToString();
                    TrainingUseHpPotionsCheckBox.IsChecked = legacy.UseHpPotions;
                    TrainingUseMpPotionsCheckBox.IsChecked = legacy.UseMpPotions;
                    TrainingReturnToTownCheckBox.IsChecked = legacy.ReturnToTownOnDeath;
                }
            }
            TrainingSettingsStatusText.Text = "Training areas and preferences loaded. Game actions still require the game engine.";
        }
        catch (Exception ex) { TrainingSettingsStatusText.Text = "Could not load training data: " + ex.Message; }
    }

    private void LoadTrainingAreas()
    {
        var areas = _trainingAreaService.GetAreas();
        TrainingAreasDataGrid.ItemsSource = areas.Select(a => new TrainingAreaRow
        {
            Id = a.Id, Name = a.Name,
            Coordinates = a.HasCoordinates ? $"{a.X}, {a.Y}, {a.Z}" : "Not set",
            Radius = a.Radius, PickRadius = a.PickRadius, AreaType = a.AreaType,
            LevelRange = a.MinimumLevel.HasValue || a.MaximumLevel.HasValue
                ? $"{a.MinimumLevel?.ToString() ?? "1"} - {a.MaximumLevel?.ToString() ?? "140"}" : "Any",
            Status = a.IsEnabled ? "Enabled" : "Disabled",
            ScriptName = string.IsNullOrWhiteSpace(a.ScriptPath) ? "None" : Path.GetFileName(a.ScriptPath)
        }).ToList();
        TrainingAreasCountText.Text = $"{areas.Count} training area(s)";
    }

    private void SaveTrainingAreaButton_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(TrainingAreaXTextBox.Text, out int x) ||
            !int.TryParse(TrainingAreaYTextBox.Text, out int y) ||
            !int.TryParse(TrainingAreaZTextBox.Text, out int z) ||
            !int.TryParse(TrainingAreaRadiusTextBox.Text, out int radius) ||
            !int.TryParse(TrainingAreaPickRadiusTextBox.Text, out int pickRadius))
        { TrainingSettingsStatusText.Text = "Coordinates and radius values must be valid whole numbers."; return; }

        int? min = ParseOptionalTrainingInt(TrainingAreaMinLevelTextBox.Text);
        int? max = ParseOptionalTrainingInt(TrainingAreaMaxLevelTextBox.Text);
        if ((!string.IsNullOrWhiteSpace(TrainingAreaMinLevelTextBox.Text) && min is null) ||
            (!string.IsNullOrWhiteSpace(TrainingAreaMaxLevelTextBox.Text) && max is null))
        { TrainingSettingsStatusText.Text = "Level conditions must be whole numbers."; return; }

        try
        {
            var old = _editingTrainingAreaId.HasValue
                ? _trainingAreaService.GetAreas().FirstOrDefault(a => a.Id == _editingTrainingAreaId.Value) : null;
            var saved = _trainingAreaService.SaveArea(new TrainingArea
            {
                Id = _editingTrainingAreaId ?? Guid.NewGuid(), Name = TrainingAreaNameTextBox.Text,
                X = x, Y = y, Z = z, HasCoordinates = true, Radius = radius, PickRadius = pickRadius,
                AreaType = (TrainingAreaTypeComboBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Radius",
                IsEnabled = TrainingAreaEnabledCheckBox.IsChecked == true, MinimumLevel = min, MaximumLevel = max,
                ScriptPath = TrainingAreaScriptPathText.Text == "No walk script assigned" ? old?.ScriptPath : TrainingAreaScriptPathText.Text,
                PolygonPoints = ParseTrainingPolygonPoints((TrainingAreaTypeComboBox.SelectedItem as ComboBoxItem)?.Content?.ToString() == "Polygon" ? TrainingAreaPolygonPointsTextBox.Text : string.Empty)
            });
            _editingTrainingAreaId = saved.Id;
            LoadTrainingAreas();
            TrainingSettingsStatusText.Text = "Training area saved locally. Position capture and walking are not connected yet.";
            AddLog("Saved training area: " + saved.Name);
        }
        catch (Exception ex) { TrainingSettingsStatusText.Text = "Could not save training area: " + ex.Message; }
    }

    private static List<TrainingAreaPoint> ParseTrainingPolygonPoints(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return new List<TrainingAreaPoint>();
        var points = new List<TrainingAreaPoint>();
        foreach (var item in value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var coordinates = item.Split(',', StringSplitOptions.TrimEntries);
            if (coordinates.Length != 2 ||
                !int.TryParse(coordinates[0], out var pointX) ||
                !int.TryParse(coordinates[1], out var pointY))
                throw new FormatException("Polygon points must use the format X,Y; X,Y; X,Y.");
            points.Add(new TrainingAreaPoint(pointX, pointY));
        }
        return points;
    }

    private static int? ParseOptionalTrainingInt(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : int.TryParse(value, out int parsed) ? parsed : null;

    private void NewTrainingAreaButton_Click(object sender, RoutedEventArgs e)
    {
        _editingTrainingAreaId = null;
        TrainingAreasDataGrid.SelectedItem = null;
        TrainingAreaNameTextBox.Clear();
        TrainingAreaXTextBox.Text = TrainingAreaYTextBox.Text = TrainingAreaZTextBox.Text = "0";
        TrainingAreaRadiusTextBox.Text = TrainingAreaPickRadiusTextBox.Text = "50";
        TrainingAreaTypeComboBox.SelectedIndex = 0;
        TrainingAreaPolygonPointsTextBox.Clear();
        TrainingAreaMinLevelTextBox.Clear(); TrainingAreaMaxLevelTextBox.Clear();
        TrainingAreaEnabledCheckBox.IsChecked = true;
        TrainingAreaScriptPathText.Text = "No walk script assigned";
    }

    private void TrainingAreasDataGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TrainingAreasDataGrid.SelectedItem is not TrainingAreaRow row) return;
        var a = _trainingAreaService.GetAreas().FirstOrDefault(x => x.Id == row.Id);
        if (a is null) return;
        _editingTrainingAreaId = a.Id;
        TrainingAreaNameTextBox.Text = a.Name;
        TrainingAreaXTextBox.Text = a.X.ToString(); TrainingAreaYTextBox.Text = a.Y.ToString(); TrainingAreaZTextBox.Text = a.Z.ToString();
        TrainingAreaRadiusTextBox.Text = a.Radius.ToString(); TrainingAreaPickRadiusTextBox.Text = a.PickRadius.ToString();
        TrainingAreaTypeComboBox.SelectedIndex = a.AreaType == "Polygon" ? 1 : 0;
        TrainingAreaPolygonPointsTextBox.Text = string.Join("; ", a.PolygonPoints.Select(point => $"{point.X},{point.Y}"));
        TrainingAreaMinLevelTextBox.Text = a.MinimumLevel?.ToString() ?? "";
        TrainingAreaMaxLevelTextBox.Text = a.MaximumLevel?.ToString() ?? "";
        TrainingAreaEnabledCheckBox.IsChecked = a.IsEnabled;
        TrainingAreaScriptPathText.Text = a.ScriptPath ?? "No walk script assigned";
    }

    private void DeleteTrainingAreaButton_Click(object sender, RoutedEventArgs e)
    {
        if (TrainingAreasDataGrid.SelectedItem is not TrainingAreaRow row)
        { TrainingSettingsStatusText.Text = "Select a training area first."; return; }
        if (_trainingAreaService.DeleteArea(row.Id))
        {
            NewTrainingAreaButton_Click(sender, e); LoadTrainingAreas();
            TrainingSettingsStatusText.Text = "Training area deleted.";
            AddLog("Deleted training area: " + row.Name);
        }
    }

    private void BrowseTrainingScriptButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Select walk script", Filter = "Script files (*.txt;*.ini;*.json)|*.txt;*.ini;*.json|All files (*.*)|*.*", CheckFileExists = true };
        if (dialog.ShowDialog(this) == true) TrainingAreaScriptPathText.Text = dialog.FileName;
    }

    private void SaveTrainingSettingsButton_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(TrainingHpThresholdTextBox.Text, out int hp) || hp is < 1 or > 100 ||
            !int.TryParse(TrainingMpThresholdTextBox.Text, out int mp) || mp is < 1 or > 100)
        { TrainingSettingsStatusText.Text = "HP and MP potion thresholds must be between 1 and 100."; return; }
        if (!int.TryParse(TrainingScriptDelayTextBox.Text, out int delay) ||
            !int.TryParse(TrainingStuckBackTextBox.Text, out int back) ||
            !int.TryParse(TrainingStuckReturnTextBox.Text, out int ret))
        { TrainingSettingsStatusText.Text = "Script timing values must be valid whole numbers."; return; }

        try
        {
            _trainingAreaService.SaveOptions(new TrainingAreaOptions
            {
                DontWalkAround = TrainingDontWalkAroundCheckBox.IsChecked == true,
                UseTreasureBoxes = TrainingTreasureBoxesCheckBox.IsChecked == true,
                UseEventNpcs = TrainingEventNpcsCheckBox.IsChecked == true,
                EquipBetterItems = TrainingEquipBetterItemsCheckBox.IsChecked == true,
                SummonFlowers = TrainingSummonFlowersCheckBox.IsChecked == true,
                UseRepairHammer = TrainingRepairHammerCheckBox.IsChecked == true,
                UseBerserkRegeneration = TrainingBerserkPotionCheckBox.IsChecked == true,
                UseEnergyOfLife = TrainingEnergyLifeCheckBox.IsChecked == true,
                UseEnergyOfLifeForBerserk = TrainingEnergyBerserkCheckBox.IsChecked == true,
                ReverseOnDeath = TrainingReverseDeathCheckBox.IsChecked == true,
                ReverseAfterReturn = TrainingReverseReturnCheckBox.IsChecked == true,
                UseSummonScrolls = TrainingSummonScrollsCheckBox.IsChecked == true,
                WaitForStrongMonsters = TrainingWaitStrongCheckBox.IsChecked == true,
                UseSpeedDrugs = TrainingSpeedDrugsCheckBox.IsChecked == true,
                SpeedDrugsOnlyInScript = TrainingSpeedScriptOnlyCheckBox.IsChecked == true,
                EnableCollisionDetection = TrainingCollisionEnabledCheckBox.IsChecked == true,
                NavigateAroundObstacles = TrainingNavigateObstaclesCheckBox.IsChecked == true,
                NavigateToDrops = TrainingNavigateDropsCheckBox.IsChecked == true,
                DisableSamarkand = TrainingDisableSamarkandCheckBox.IsChecked == true,
                DisableAlexandria = TrainingDisableAlexandriaCheckBox.IsChecked == true,
                DisableGuideNpcs = TrainingDisableGuideCheckBox.IsChecked == true,
                IgnoreTeleportLevel = TrainingIgnoreTeleportLevelCheckBox.IsChecked == true,
                SkipTownScript = TrainingSkipTownScriptCheckBox.IsChecked == true,
                ContinueTownScript = TrainingContinueTownScriptCheckBox.IsChecked == true,
                ReturnWhenScriptCannotContinue = TrainingReturnScriptFailCheckBox.IsChecked == true,
                AvoidStatueOfJustice = TrainingAvoidStatueCheckBox.IsChecked == true,
                GoBackCoordinateWhenStuck = TrainingGoBackStuckCheckBox.IsChecked == true,
                GoBackWhenStuckSeconds = back, ReturnWhenStuck = TrainingReturnStuckCheckBox.IsChecked == true,
                ReturnWhenStuckSeconds = ret, RideFellowPet = TrainingRidePetCheckBox.IsChecked == true,
                RemountInCaves = TrainingRemountCavesCheckBox.IsChecked == true,
                UseNpcTeleportForRecall = TrainingNpcRecallCheckBox.IsChecked == true,
                UseNpcTeleportForDeath = TrainingNpcDeathCheckBox.IsChecked == true,
                ScriptWalkDelayMs = delay
            });
            var legacy = new LegacyTrainingSettings
            {
                HpThreshold = hp, MpThreshold = mp,
                UseHpPotions = TrainingUseHpPotionsCheckBox.IsChecked == true,
                UseMpPotions = TrainingUseMpPotionsCheckBox.IsChecked == true,
                ReturnToTownOnDeath = TrainingReturnToTownCheckBox.IsChecked == true
            };
            Directory.CreateDirectory(Path.GetDirectoryName(TrainingSettingsPath)!);
            var temp = TrainingSettingsPath + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(legacy, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temp, TrainingSettingsPath, true);
            TrainingSettingsStatusText.Text = "Training preferences saved locally. Game automation is not active until engine integration.";
            AddLog("Training options saved");
        }
        catch (Exception ex) { TrainingSettingsStatusText.Text = "Could not save training settings: " + ex.Message; }
    }

    private sealed class LegacyTrainingSettings
    {
        public int HpThreshold { get; set; } = 70;
        public int MpThreshold { get; set; } = 50;
        public bool UseHpPotions { get; set; } = true;
        public bool UseMpPotions { get; set; } = true;
        public bool ReturnToTownOnDeath { get; set; }
    }

    private sealed class TrainingAreaRow
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = "";
        public string Coordinates { get; set; } = "";
        public int Radius { get; set; }
        public int PickRadius { get; set; }
        public string AreaType { get; set; } = "";
        public string LevelRange { get; set; } = "";
        public string Status { get; set; } = "";
        public string ScriptName { get; set; } = "";
    }

    private static string ProtectionSettingsPath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SilkroadBot",
            "protection-settings.json");

    private void LoadProtectionSettings()
    {
        try
        {
            if (!File.Exists(ProtectionSettingsPath))
            {
                ProtectionSettingsStatusText.Text = "No saved protection settings. Defaults are shown.";
                return;
            }

            var settings = JsonSerializer.Deserialize<ProtectionSettings>(File.ReadAllText(ProtectionSettingsPath));
            if (settings is null)
            {
                ProtectionSettingsStatusText.Text = "Saved settings were empty. Defaults are shown.";
                return;
            }

            ProtectionHpTextBox.Text = settings.CriticalHpThreshold.ToString();
            ProtectionMpTextBox.Text = settings.LowMpThreshold.ToString();
            ProtectionStopOnDeathCheckBox.IsChecked = settings.StopOnDeath;
            ProtectionStopOnDisconnectCheckBox.IsChecked = settings.StopOnDisconnect;
            ProtectionAlertLowHpCheckBox.IsChecked = settings.AlertLowHp;
            ProtectionAlertLowMpCheckBox.IsChecked = settings.AlertLowMp;
            ProtectionAlertInventoryFullCheckBox.IsChecked = settings.AlertInventoryFull;
            ProtectionSettingsStatusText.Text = "Saved protection preferences loaded.";
        }
        catch (Exception ex)
        {
            ProtectionSettingsStatusText.Text = $"Could not load protection settings: {ex.Message}";
        }
    }

    private void SaveProtectionSettingsButton_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(ProtectionHpTextBox.Text, out int hp) || hp is < 1 or > 100)
        {
            ProtectionSettingsStatusText.Text = "Critical HP threshold must be between 1 and 100.";
            ProtectionHpTextBox.Focus();
            return;
        }

        if (!int.TryParse(ProtectionMpTextBox.Text, out int mp) || mp is < 1 or > 100)
        {
            ProtectionSettingsStatusText.Text = "Low MP threshold must be between 1 and 100.";
            ProtectionMpTextBox.Focus();
            return;
        }

        try
        {
            var settings = new ProtectionSettings
            {
                CriticalHpThreshold = hp,
                LowMpThreshold = mp,
                StopOnDeath = ProtectionStopOnDeathCheckBox.IsChecked == true,
                StopOnDisconnect = ProtectionStopOnDisconnectCheckBox.IsChecked == true,
                AlertLowHp = ProtectionAlertLowHpCheckBox.IsChecked == true,
                AlertLowMp = ProtectionAlertLowMpCheckBox.IsChecked == true,
                AlertInventoryFull = ProtectionAlertInventoryFullCheckBox.IsChecked == true
            };

            Directory.CreateDirectory(Path.GetDirectoryName(ProtectionSettingsPath)!);
            string temporaryPath = ProtectionSettingsPath + ".tmp";
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporaryPath, ProtectionSettingsPath, true);
            ProtectionSettingsStatusText.Text = "Protection preferences saved locally. Automatic reactions are not active yet.";
            AddLog("Protection preferences saved");
        }
        catch (Exception ex)
        {
            ProtectionSettingsStatusText.Text = $"Could not save protection settings: {ex.Message}";
            AddLog($"Protection settings save failed: {ex.Message}");
        }
    }

    private void ResetProtectionSettingsButton_Click(object sender, RoutedEventArgs e)
    {
        ProtectionHpTextBox.Text = "25";
        ProtectionMpTextBox.Text = "15";
        ProtectionStopOnDeathCheckBox.IsChecked = true;
        ProtectionStopOnDisconnectCheckBox.IsChecked = true;
        ProtectionAlertLowHpCheckBox.IsChecked = true;
        ProtectionAlertLowMpCheckBox.IsChecked = true;
        ProtectionAlertInventoryFullCheckBox.IsChecked = true;
        ProtectionSettingsStatusText.Text = "Defaults restored in the form. Press Save Settings to keep them.";
    }

    private sealed class ProtectionSettings
    {
        public int CriticalHpThreshold { get; set; } = 25;
        public int LowMpThreshold { get; set; } = 15;
        public bool StopOnDeath { get; set; } = true;
        public bool StopOnDisconnect { get; set; } = true;
        public bool AlertLowHp { get; set; } = true;
        public bool AlertLowMp { get; set; } = true;
        public bool AlertInventoryFull { get; set; } = true;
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
        DetectGameClientButton.Content = "CHECKING...";
        try
        {
            RefreshGameClientSessionDisplay(writeLog: true);
        }
        finally
        {
            DetectGameClientButton.IsEnabled = true;
            DetectGameClientButton.Content = "DETECT GAME CLIENT";
        }
    }

    private void RefreshGameClientSessionDisplay(bool writeLog = false)
    {
        try
        {
            var selectedProfile = ConnectionClientComboBox.SelectedItem as ClientInstance;
            IServerAdapter? adapter = null;

            if (selectedProfile is not null &&
                TryResolveServerProfile(selectedProfile.ServerProfile, out var serverName, out var clientVersion))
            {
                adapter = _connectionService.FindAdapter(serverName, clientVersion);
            }

            var runningClients = _gameClientService.FindRunningClients();
            var verifiedEvaluations = _clientManagerService.GetInstances()
                .Select(profile =>
                {
                    IServerAdapter? profileAdapter = null;
                    if (TryResolveServerProfile(profile.ServerProfile, out var profileServer, out var profileVersion))
                        profileAdapter = _connectionService.FindAdapter(profileServer, profileVersion);

                    return _gameClientSessionService.Evaluate(profile, runningClients, profileAdapter);
                })
                .ToArray();
            _verifiedClientSessions.Refresh(verifiedEvaluations);

            var result = _gameClientSessionService.Evaluate(
                selectedProfile,
                runningClients,
                adapter);

            GameClientStatusText.Text = $"Status: {result.State} - {result.Message}";
            GameClientStatusText.Foreground = result.State == GameClientSessionState.Verified
                ? Brushes.Green
                : result.State == GameClientSessionState.ClientNotRunning
                    ? Brushes.OrangeRed
                    : GetTextBrush();

            GameClientProcessIdText.Text = result.Client is null
                ? "Process ID: -"
                : $"Process ID: {result.Client.ProcessId}";
            GameClientPathText.Text = result.Client is null
                ? selectedProfile is null ? "Executable: -" : $"Executable: {selectedProfile.ExecutablePath}"
                : $"Executable: {result.Client.ExecutablePath}";
            GameClientStartTimeText.Text = result.Client is null
                ? "Started: -"
                : $"Started: {result.Client.StartTime:yyyy-MM-dd HH:mm:ss}\n" +
                  $"SHA256: {(result.State == GameClientSessionState.Verified ? "Verified" : "Unverified")}";

            ConnectionLoginStatusText.Text = "Login: Not established / not implemented";
            ConnectionLoginStatusText.Foreground = GetTextBrush();

            if (writeLog)
                AddLog($"Client session state: {result.State}. {result.Message}");
        }
        catch (Exception ex)
        {
            GameClientStatusText.Text = "Status: Detection Error";
            GameClientStatusText.Foreground = Brushes.OrangeRed;
            if (writeLog)
                AddLog($"Game client session evaluation failed: {ex.Message}");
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

        RefreshGameClientSessionDisplay();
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

    private async void InspectClientButton_Click(object sender, RoutedEventArgs e)
    {
        var executablePath = ClientExecutablePathTextBox.Text;
        if (string.IsNullOrWhiteSpace(executablePath) || !File.Exists(executablePath))
        {
            ClientFingerprintStatusText.Text = "Select a valid sro_client.exe first.";
            return;
        }

        try
        {
            ClientFingerprintStatusText.Text = "Inspecting selected client files (read-only)...";
            var fingerprint = await _clientInstallationInspector.InspectAsync(executablePath);

            var dialog = new SaveFileDialog
            {
                Title = "Save xBot client fingerprint report",
                Filter = "JSON report (*.json)|*.json",
                FileName = "xbot-client-fingerprint.json",
                AddExtension = true,
                DefaultExt = ".json",
                OverwritePrompt = true
            };

            if (dialog.ShowDialog(this) != true)
            {
                ClientFingerprintStatusText.Text = $"Fingerprint ready. EXE SHA-256: {fingerprint.ExecutableSha256}";
                return;
            }

            var json = JsonSerializer.Serialize(fingerprint, new JsonSerializerOptions { WriteIndented = true });
            await File.WriteAllTextAsync(dialog.FileName, json);
            ClientFingerprintStatusText.Text =
                $"Report saved. EXE SHA-256: {fingerprint.ExecutableSha256}" +
                (fingerprint.MediaArchive is null
                    ? " | Media.pk2 not found beside executable."
                    : $" | Media.pk2 SHA-256: {fingerprint.MediaArchive.Sha256}");
            AddLog("Generated read-only client installation fingerprint report");
        }
        catch (Exception ex)
        {
            ClientFingerprintStatusText.Text = "Client inspection failed: " + ex.Message;
            AddLog("Client installation fingerprint failed");
        }
    }

    private void RefreshClientsButton_Click(object sender, RoutedEventArgs e)
    {
        RefreshClientInstances();
        AddLog("Saved clients and running game processes refreshed");
    }

    private void ClientTelemetryStatusChanged(ClientSessionTelemetryStatus status)
    {
        _ = Dispatcher.BeginInvoke(new Action(() =>
        {
            if (ClientManagerPage.Visibility == Visibility.Visible)
                RefreshClientInstances();
        }));
    }

    private void RefreshClientInstances()
    {
        try
        {
            var savedClients = _clientManagerService.GetInstances();
            var runningClients = _gameClientService.FindRunningClients();
            var verifiedSessions = _verifiedClientSessions.GetCurrent();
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
                    ProcessId = process?.ProcessId.ToString() ?? "-",
                    TelemetryStatus = GetTelemetryStatus(process?.ProcessId, verifiedSessions)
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
                    ProcessId = process.ProcessId.ToString(),
                    TelemetryStatus = GetTelemetryStatus(process.ProcessId, verifiedSessions)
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

    private string GetTelemetryStatus(
        int? processId,
        IReadOnlyList<VerifiedClientProcessSession> verifiedSessions)
    {
        if (processId is null)
            return "Not running";

        var session = verifiedSessions.FirstOrDefault(x => x.Process.ProcessId == processId.Value);
        if (session is null)
            return "Not verified";

        var status = _clientSessionTelemetryManager.GetStatus(session.SessionId);
        return status is null
            ? "Checking..."
            : status.State switch
            {
                ClientTelemetryState.Unsupported => "Unsupported",
                ClientTelemetryState.Starting => "Starting",
                ClientTelemetryState.Active => "Active",
                ClientTelemetryState.Failed => string.IsNullOrWhiteSpace(status.ErrorCode)
                    ? "Failed"
                    : $"Failed ({status.ErrorCode})",
                ClientTelemetryState.Stopped => "Stopped",
                _ => "Unknown"
            };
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
        public string TelemetryStatus { get; set; } = "-";
    }

    // ==========================================

    // ==========================================
    // NAVIGATION PLANNER
    // ==========================================

    private void RefreshNavigationSessionsButton_Click(object sender, RoutedEventArgs e) =>
        RefreshNavigationSessions();

    private void RefreshNavigationSessions()
    {
        var previous = NavigationSessionComboBox.SelectedValue as Guid?;
        var sessions = _verifiedClientSessions.GetCurrent()
            .Select(session => new NavigationSessionOption(
                session.SessionId,
                $"PID {session.Process.ProcessId} | {session.ClientVersion ?? "Unknown"} | {session.ServerName ?? "Unassigned"}"))
            .ToList();
        NavigationSessionComboBox.ItemsSource = sessions;
        if (previous.HasValue && sessions.Any(x => x.SessionId == previous.Value))
            NavigationSessionComboBox.SelectedValue = previous.Value;
        else if (sessions.Count > 0)
            NavigationSessionComboBox.SelectedIndex = 0;

        NavigationStatusText.Text = sessions.Count == 0
            ? "No verified client process session is currently available. Open the Clients page and refresh client detection."
            : $"{sessions.Count} verified client session(s) available. Verified process does not necessarily mean the character is logged in.";
    }

    private void LoadNavigationGraphButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Select xBot Navigation Graph",
            Filter = "xBot navigation graph (*.json)|*.json|JSON files (*.json)|*.json",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            var graph = _navigationGraphFileReader.Read(dialog.FileName);
            _loadedNavigationGraph = graph;
            NavigationDestinationComboBox.ItemsSource = graph.Nodes
                .Select(node => new NavigationNodeOption(
                    node.Id,
                    $"{node.Id}  ({node.X}, {node.Y})" +
                    (string.IsNullOrWhiteSpace(node.Region) ? string.Empty : $" | {node.Region}")))
                .ToList();
            if (graph.Nodes.Count > 0)
                NavigationDestinationComboBox.SelectedIndex = 0;

            NavigationStatusText.Text =
                $"Loaded {graph.Nodes.Count:N0} nodes and {graph.Edges.Count:N0} edges from {Path.GetFileName(dialog.FileName)}. " +
                "This is an xBot graph file, not an automatically extracted Silkroad map.";
            NavigationRouteTextBox.Text = "Graph loaded. Select a verified client session and destination, then click PLAN ROUTE.";
            AddLog($"Loaded navigation graph: {Path.GetFileName(dialog.FileName)}");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or FormatException or ArgumentException)
        {
            _loadedNavigationGraph = null;
            NavigationDestinationComboBox.ItemsSource = null;
            NavigationStatusText.Text = "Could not load navigation graph: " + exception.Message;
            NavigationRouteTextBox.Text = "No route planned.";
        }
    }

    private void PlanNavigationRouteButton_Click(object sender, RoutedEventArgs e)
    {
        if (_loadedNavigationGraph is null)
        {
            NavigationStatusText.Text = "Load a valid xBot navigation graph first.";
            return;
        }

        if (NavigationSessionComboBox.SelectedValue is not Guid sessionId || sessionId == Guid.Empty)
        {
            NavigationStatusText.Text = "Select a verified client process session first.";
            return;
        }

        if (NavigationDestinationComboBox.SelectedValue is not string destinationId ||
            string.IsNullOrWhiteSpace(destinationId))
        {
            NavigationStatusText.Text = "Select a destination node from the imported graph.";
            return;
        }

        if (!double.TryParse(NavigationSnapDistanceTextBox.Text, out var maximumSnapDistance) ||
            !double.IsFinite(maximumSnapDistance) || maximumSnapDistance < 0)
        {
            NavigationStatusText.Text = "Maximum snap distance must be a finite non-negative number.";
            return;
        }

        var result = _sessionNavigationRoutePlanningService.Plan(
            sessionId, _loadedNavigationGraph, destinationId, maximumSnapDistance);
        var route = result.Route;
        var routeStatus = route?.Status ??
            (result.Status == SessionNavigationPlanStatus.Unreachable
                ? NavigationRouteStatus.Unreachable
                : NavigationRouteStatus.InvalidRequest);
        _navigationPlanStateStore.Publish(new NavigationPlanSnapshot(
            sessionId, "ui-navigation-plan", routeStatus,
            route?.NodeIds ?? Array.Empty<string>(), route?.TotalCost ?? 0,
            result.Message, DateTimeOffset.UtcNow));

        NavigationStatusText.Text = result.Message;
        NavigationRouteTextBox.Text = result.IsFound && route is not null
            ? $"Start node: {result.StartNodeId}{Environment.NewLine}" +
              $"Destination: {result.DestinationNodeId}{Environment.NewLine}" +
              $"Total graph cost: {route.TotalCost:G}{Environment.NewLine}{Environment.NewLine}" +
              string.Join(Environment.NewLine, route.NodeIds.Select((node, index) => $"{index + 1}. {node}")) +
              $"{Environment.NewLine}{Environment.NewLine}Planning only. No movement command was sent."
            : $"Planning status: {result.Status}{Environment.NewLine}{result.Message}";

        AddLog($"Navigation planning result: {result.Status}");
    }

    private sealed record NavigationSessionOption(Guid SessionId, string Label);
    private sealed record NavigationNodeOption(string NodeId, string Label);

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
