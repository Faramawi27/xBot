using System;
using System.IO;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SilkroadBot.Application.Abstractions.Repositories;
using SilkroadBot.Application.Connections;
using SilkroadBot.Application.Clients;
using SilkroadBot.Application.Plugins;
using SilkroadBot.Application.Plugins.Events;
using SilkroadBot.Application.Plugins.Runtime;
using SilkroadBot.Application.Services;
using SilkroadBot.Application.Runtime;
using SilkroadBot.Application.Skills;
using SilkroadBot.Application.Inventory;
using SilkroadBot.Application.Party;
using SilkroadBot.Application.Pets;
using SilkroadBot.Application.Training;
using SilkroadBot.Application.Combat;
using SilkroadBot.Application.Tasks;
using SilkroadBot.Application.Navigation;
using SilkroadBot.Domain.Connections.Adapters;
using SilkroadBot.Infrastructure.Connections;
using SilkroadBot.Infrastructure.Connections.Adapters;
using SilkroadBot.Infrastructure.Data;
using SilkroadBot.Infrastructure.Repositories;
using SilkroadBot.Infrastructure.Plugins;
using SilkroadBot.Infrastructure.Navigation;

namespace SilkroadBot.DependencyInjection;

public static class ServiceRegistration
{
    public static IServiceCollection AddSilkroadBot(
        this IServiceCollection services)
    {
        var appDataPath = Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData),
            "SilkroadBot");

        Directory.CreateDirectory(appDataPath);

        var databasePath = Path.Combine(
            appDataPath,
            "silkroadbot.db");

        services.AddDbContextFactory<SilkroadBotDbContext>(options =>
            options.UseSqlite($"Data Source={databasePath}"));

        // Repositories
        services.AddScoped<IGameServerRepository, GameServerRepository>();
        services.AddScoped<ICharacterRepository, CharacterRepository>();
        services.AddScoped<IProfileRepository, ProfileRepository>();

        // Application Services
        services.AddScoped<GameServerService>();
        services.AddScoped<CharacterService>();
        services.AddScoped<ProfileService>();

        // Connection Services
        services.AddScoped<ConnectionService>();
        services.AddScoped<GameClientService>();
        services.AddSingleton<GameClientSessionService>();
        services.AddSingleton<VerifiedClientProcessSessionRegistry>();
        services.AddSingleton(CharacterSessionStateStore.Shared);
        services.AddSingleton<ClientManagerService>();
        services.AddSingleton<TrainingAreaService>();
        services.AddSingleton(CharacterSkillStateStore.Shared);
        services.AddSingleton<InventoryStateStore>();
        services.AddSingleton<PartyStateStore>();
        services.AddSingleton<PetStateStore>();
        services.AddSingleton<CharacterTrainingTelemetryStateStore>();
        services.AddSingleton<MonsterTelemetryStateStore>();
        services.AddSingleton(SkillReferenceCatalogStore.Shared);
        services.AddSingleton<CharacterSkillSnapshotEnricher>();
        services.AddSingleton(CharacterSkillPresentationService.Shared);
        services.AddSingleton<CharacterSkillSessionManager>();
        services.AddSingleton<CharacterSessionLifecycleCoordinator>();
        services.AddSingleton<ClientSessionTelemetryManager>();
        services.AddSingleton<IPluginPermissionGrantPersistence, SqlitePluginPermissionGrantPersistence>();
        services.AddSingleton<PluginPermissionGrantStore>();
        services.AddSingleton<PluginUiPanelStore>();
        services.AddSingleton<PluginManifestDiscovery>();
        services.AddSingleton<PluginManagementService>();
        services.AddSingleton<PluginEventDispatcher>();
        services.AddSingleton<PluginWorkerEventBridge>();
        services.AddSingleton<PluginCapabilityBroker>();
        services.AddSingleton<PluginWorkerLaunchOptions>();
        services.AddSingleton<IPluginWorkerLauncher, ProcessPluginWorkerLauncher>();
        services.AddSingleton<PluginWorkerSupervisor>();

        // Server Adapters
        services.AddSingleton<IServerAdapter, DuckRoadAdapter>();
        services.AddSingleton<ServerAdapterRegistry>();
        services.AddSingleton<IClientAdapter, SilkroadClient1611Adapter>();
        services.AddSingleton<ClientAdapterRegistry>();
        services.AddSingleton<ClientInstallationInspector>();
        services.AddSingleton<BotEngineCoordinator>();
        services.AddSingleton<SessionTrainingRuntimeService>();
        services.AddSingleton<SessionAttackRuntimeService>();
        services.AddSingleton<CombatCycleRuntimeService>();
        services.AddSingleton<BotTaskCoordinator>();
        services.AddSingleton<NavigationPlanStateStore>();
        services.AddSingleton<CharacterWorldPositionStateStore>();
        services.AddSingleton<SessionNavigationRoutePlanningService>();
        services.AddSingleton<NavigationGraphFileReader>();

        return services;
    }
}
