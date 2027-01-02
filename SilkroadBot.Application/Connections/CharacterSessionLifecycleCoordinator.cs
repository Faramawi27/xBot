namespace SilkroadBot.Application.Connections;

/// <summary>
/// Keeps character and learned-skill state aligned with verified client process lifetime.
/// A process disappearing clears its session data; no login state is inferred.
/// </summary>
public sealed class CharacterSessionLifecycleCoordinator : IDisposable
{
    private readonly object gate = new();
    private readonly VerifiedClientProcessSessionRegistry processRegistry;
    private readonly CharacterSessionStateStore characterStore;
    private readonly SilkroadBot.Application.Skills.CharacterSkillStateStore skillStore;
    private readonly SilkroadBot.Application.Skills.CharacterSkillSessionManager skillSessionManager;
    private readonly SilkroadBot.Application.Inventory.InventoryStateStore? inventoryStore;
    private readonly SilkroadBot.Application.Party.PartyStateStore? partyStore;
    private readonly SilkroadBot.Application.Pets.PetStateStore? petStore;
    private readonly SilkroadBot.Application.Training.CharacterTrainingTelemetryStateStore? trainingTelemetryStore;
    private readonly SilkroadBot.Application.Combat.MonsterTelemetryStateStore? monsterTelemetryStore;
    private readonly SilkroadBot.Application.Services.CombatCycleRuntimeService? combatCycleRuntime;
    private readonly SilkroadBot.Application.Tasks.BotTaskCoordinator? taskCoordinator;
    private readonly SilkroadBot.Application.Navigation.NavigationPlanStateStore? navigationPlanStore;
    private readonly SilkroadBot.Application.Navigation.CharacterWorldPositionStateStore? worldPositionStore;
    private HashSet<Guid> activeSessionIds = [];
    private bool disposed;

    public CharacterSessionLifecycleCoordinator(
        VerifiedClientProcessSessionRegistry processRegistry,
        CharacterSessionStateStore characterStore,
        SilkroadBot.Application.Skills.CharacterSkillStateStore skillStore,
        SilkroadBot.Application.Skills.CharacterSkillSessionManager skillSessionManager,
        SilkroadBot.Application.Inventory.InventoryStateStore? inventoryStore = null,
        SilkroadBot.Application.Party.PartyStateStore? partyStore = null,
        SilkroadBot.Application.Pets.PetStateStore? petStore = null,
        SilkroadBot.Application.Training.CharacterTrainingTelemetryStateStore? trainingTelemetryStore = null,
        SilkroadBot.Application.Combat.MonsterTelemetryStateStore? monsterTelemetryStore = null,
        SilkroadBot.Application.Services.CombatCycleRuntimeService? combatCycleRuntime = null,
        SilkroadBot.Application.Tasks.BotTaskCoordinator? taskCoordinator = null,
        SilkroadBot.Application.Navigation.NavigationPlanStateStore? navigationPlanStore = null,
        SilkroadBot.Application.Navigation.CharacterWorldPositionStateStore? worldPositionStore = null)
    {
        this.processRegistry = processRegistry ?? throw new ArgumentNullException(nameof(processRegistry));
        this.characterStore = characterStore ?? throw new ArgumentNullException(nameof(characterStore));
        this.skillStore = skillStore ?? throw new ArgumentNullException(nameof(skillStore));
        this.skillSessionManager = skillSessionManager ?? throw new ArgumentNullException(nameof(skillSessionManager));
        this.inventoryStore = inventoryStore;
        this.partyStore = partyStore;
        this.petStore = petStore;
        this.trainingTelemetryStore = trainingTelemetryStore;
        this.monsterTelemetryStore = monsterTelemetryStore;
        this.combatCycleRuntime = combatCycleRuntime;
        this.taskCoordinator = taskCoordinator;
        this.navigationPlanStore = navigationPlanStore;
        this.worldPositionStore = worldPositionStore;

        processRegistry.SessionsChanged += OnSessionsChanged;
        Reconcile(processRegistry.GetCurrent());
    }

    public IReadOnlySet<Guid> ActiveSessionIds
    {
        get
        {
            lock (gate)
                return new HashSet<Guid>(activeSessionIds);
        }
    }

    private void OnSessionsChanged(IReadOnlyList<VerifiedClientProcessSession> _) =>
        Reconcile(processRegistry.GetCurrent());

    private void Reconcile(IReadOnlyList<VerifiedClientProcessSession> sessions)
    {
        var incoming = sessions.Select(x => x.SessionId).ToHashSet();
        Guid[] removed;

        lock (gate)
        {
            if (disposed)
                return;

            removed = activeSessionIds.Where(id => !incoming.Contains(id)).ToArray();
            activeSessionIds = incoming;
        }

        foreach (var sessionId in removed)
        {
            characterStore.Clear(sessionId);
            skillSessionManager.Stop(sessionId);
            skillStore.Clear(sessionId);
            inventoryStore?.Clear(sessionId);
            partyStore?.Clear(sessionId);
            petStore?.Clear(sessionId);
            trainingTelemetryStore?.Clear(sessionId);
            monsterTelemetryStore?.Clear(sessionId);
            combatCycleRuntime?.ClearSession(sessionId);
            taskCoordinator?.RequestCancellation(sessionId);
            navigationPlanStore?.Clear(sessionId);
            worldPositionStore?.Clear(sessionId);
        }
    }

    public void Dispose()
    {
        Guid[] active;
        lock (gate)
        {
            if (disposed)
                return;

            disposed = true;
            active = activeSessionIds.ToArray();
            activeSessionIds.Clear();
        }

        processRegistry.SessionsChanged -= OnSessionsChanged;
        foreach (var sessionId in active)
        {
            characterStore.Clear(sessionId);
            skillSessionManager.Stop(sessionId);
            skillStore.Clear(sessionId);
            inventoryStore?.Clear(sessionId);
            partyStore?.Clear(sessionId);
            petStore?.Clear(sessionId);
            trainingTelemetryStore?.Clear(sessionId);
            monsterTelemetryStore?.Clear(sessionId);
            combatCycleRuntime?.ClearSession(sessionId);
            taskCoordinator?.RequestCancellation(sessionId);
            navigationPlanStore?.Clear(sessionId);
            worldPositionStore?.Clear(sessionId);
        }
    }
}
