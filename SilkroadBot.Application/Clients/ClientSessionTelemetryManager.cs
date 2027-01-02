using SilkroadBot.Application.Connections;
using SilkroadBot.Application.Skills;
using SilkroadBot.Application.Inventory;
using SilkroadBot.Application.Party;
using SilkroadBot.Application.Pets;
using SilkroadBot.Application.Training;
using SilkroadBot.Application.Combat;
using SilkroadBot.Application.Plugins.Events;
using SilkroadBot.Application.Navigation;

namespace SilkroadBot.Application.Clients;

/// <summary>
/// Starts and stops isolated adapter telemetry sessions as verified client processes appear,
/// change compatibility profile, or exit. Startup failures are contained to the affected session.
/// </summary>
public sealed class ClientSessionTelemetryManager : IDisposable
{
    private readonly VerifiedClientProcessSessionRegistry processRegistry;
    private readonly ClientAdapterRegistry adapterRegistry;
    private readonly CharacterSessionStateStore characterStore;
    private readonly CharacterSkillSessionManager skillManager;
    private readonly InventoryStateStore inventoryStore;
    private readonly PartyStateStore partyStore;
    private readonly PetStateStore petStore;
    private readonly CharacterTrainingTelemetryStateStore trainingTelemetryStore;
    private readonly MonsterTelemetryStateStore monsterTelemetryStore;
    private readonly CharacterWorldPositionStateStore worldPositionStore;
    private readonly PluginEventDispatcher? pluginEventDispatcher;
    private readonly SemaphoreSlim reconcileGate = new(1, 1);
    private readonly object gate = new();
    private readonly Dictionary<Guid, ActiveTelemetry> active = [];
    private readonly Dictionary<Guid, ClientSessionTelemetryStatus> statuses = [];
    private bool disposed;

    public ClientSessionTelemetryManager(
        VerifiedClientProcessSessionRegistry processRegistry,
        ClientAdapterRegistry adapterRegistry,
        CharacterSessionStateStore characterStore,
        CharacterSkillSessionManager skillManager,
        InventoryStateStore? inventoryStore = null,
        PartyStateStore? partyStore = null,
        PetStateStore? petStore = null,
        PluginEventDispatcher? pluginEventDispatcher = null,
        CharacterTrainingTelemetryStateStore? trainingTelemetryStore = null,
        MonsterTelemetryStateStore? monsterTelemetryStore = null,
        CharacterWorldPositionStateStore? worldPositionStore = null)
    {
        this.processRegistry = processRegistry ?? throw new ArgumentNullException(nameof(processRegistry));
        this.adapterRegistry = adapterRegistry ?? throw new ArgumentNullException(nameof(adapterRegistry));
        this.characterStore = characterStore ?? throw new ArgumentNullException(nameof(characterStore));
        this.skillManager = skillManager ?? throw new ArgumentNullException(nameof(skillManager));
        this.inventoryStore = inventoryStore ?? new InventoryStateStore();
        this.partyStore = partyStore ?? new PartyStateStore();
        this.petStore = petStore ?? new PetStateStore();
        this.trainingTelemetryStore = trainingTelemetryStore ?? new CharacterTrainingTelemetryStateStore();
        this.monsterTelemetryStore = monsterTelemetryStore ?? new MonsterTelemetryStateStore();
        this.worldPositionStore = worldPositionStore ?? new CharacterWorldPositionStateStore();
        this.pluginEventDispatcher = pluginEventDispatcher;
        processRegistry.SessionsChanged += OnSessionsChanged;
        _ = ReconcileSafelyAsync();
    }

    public event Action<ClientSessionTelemetryStatus>? StatusChanged;

    public IReadOnlyCollection<Guid> ActiveSessionIds
    {
        get { lock (gate) return active.Keys.ToArray(); }
    }

    public IReadOnlyList<ClientSessionTelemetryStatus> GetStatuses()
    {
        lock (gate) return statuses.Values.OrderBy(x => x.SessionId).ToArray();
    }

    public ClientSessionTelemetryStatus? GetStatus(Guid sessionId)
    {
        lock (gate) return statuses.GetValueOrDefault(sessionId);
    }

    private void SetStatus(Guid sessionId, ClientTelemetryState state, string message, string? errorCode = null)
    {
        var status = new ClientSessionTelemetryStatus(sessionId, state, message, DateTimeOffset.UtcNow, errorCode);
        lock (gate) statuses[sessionId] = status;
        var handlers = StatusChanged;
        if (handlers is null) return;
        foreach (Action<ClientSessionTelemetryStatus> handler in handlers.GetInvocationList())
        {
            try { handler(status); }
            catch { /* Diagnostics subscribers must not interrupt telemetry lifecycle. */ }
        }
    }

    private void OnSessionsChanged(IReadOnlyList<VerifiedClientProcessSession> sessions) =>
        _ = ReconcileSafelyAsync();

    private async Task ReconcileSafelyAsync()
    {
        try { await ReconcileAsync().ConfigureAwait(false); }
        catch (ObjectDisposedException) { }
        catch (OperationCanceledException) { }
        // Adapter startup faults are isolated per session inside ReconcileAsync.
    }

    public async Task ReconcileAsync(CancellationToken cancellationToken = default)
    {
        await reconcileGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            lock (gate) ObjectDisposedException.ThrowIf(disposed, this);

            var current = processRegistry.GetCurrent();
            var incoming = current.ToDictionary(x => x.SessionId);
            Guid[] remove;
            lock (gate)
                remove = active.Where(x => !incoming.TryGetValue(x.Key, out var session) ||
                    !SameCompatibility(x.Value.Context, session)).Select(x => x.Key).ToArray();

            foreach (var id in remove)
                Stop(id);

            foreach (var session in current)
            {
                lock (gate)
                    if (active.ContainsKey(session.SessionId))
                        continue;

                var factory = adapterRegistry.FindSessionTelemetryFactory(session.ClientVersion ?? string.Empty);
                if (factory is null)
                {
                    SetStatus(session.SessionId, ClientTelemetryState.Unsupported,
                        $"No telemetry provider is registered for client version '{session.ClientVersion ?? "unknown"}'.");
                    continue;
                }

                SetStatus(session.SessionId, ClientTelemetryState.Starting,
                    $"Starting telemetry for client version '{session.ClientVersion}'.");

                IClientSessionTelemetrySession? scope = null;
                CharacterSessionBridge? characterBridge = null;
                bool skillStarted = false;
                var inventoryBridges = new List<InventorySessionBridge>();
                var partyBridges = new List<PartySessionBridge>();
                var petBridges = new List<PetSessionBridge>();
                CharacterTrainingTelemetryBridge? trainingBridge = null;
                MonsterTelemetryBridge? monsterBridge = null;
                CharacterWorldPositionBridge? worldPositionBridge = null;
                try
                {
                    var context = new ClientSessionTelemetryContext(session);
                    scope = factory.CreateSession(context) ??
                        throw new InvalidOperationException("Telemetry factory returned a null session.");

                    if (scope.CharacterSessionProvider is { } characterProvider)
                    {
                        characterBridge = new CharacterSessionBridge(
                            session.SessionId, characterProvider, characterStore);
                        await characterBridge.StartAsync(cancellationToken).ConfigureAwait(false);
                    }

                    if (scope.CharacterSkillProvider is { } skillProvider)
                    {
                        await skillManager.StartAsync(session.SessionId, skillProvider, cancellationToken)
                            .ConfigureAwait(false);
                        skillStarted = true;
                    }

                    if (scope.InventoryProvider is { } inventoryProvider)
                    {
                        var bridge = new InventorySessionBridge(session.SessionId, inventoryProvider, inventoryStore, pluginEventDispatcher);
                        inventoryBridges.Add(bridge);
                        await bridge.StartAsync(cancellationToken).ConfigureAwait(false);
                    }
                    if (scope.PartyProvider is { } partyProvider)
                    {
                        var bridge = new PartySessionBridge(session.SessionId, partyProvider, partyStore, pluginEventDispatcher);
                        partyBridges.Add(bridge);
                        await bridge.StartAsync(cancellationToken).ConfigureAwait(false);
                    }
                    if (scope.PetProvider is { } petProvider)
                    {
                        var bridge = new PetSessionBridge(session.SessionId, petProvider, petStore, pluginEventDispatcher);
                        petBridges.Add(bridge);
                        await bridge.StartAsync(cancellationToken).ConfigureAwait(false);
                    }

                    if (scope.TrainingTelemetryProvider is { } trainingProvider)
                    {
                        trainingBridge = new CharacterTrainingTelemetryBridge(session.SessionId, trainingProvider, trainingTelemetryStore);
                        await trainingBridge.StartAsync(cancellationToken).ConfigureAwait(false);
                    }

                    if (scope.WorldPositionProvider is { } positionProvider)
                    {
                        worldPositionBridge = new CharacterWorldPositionBridge(session.SessionId, positionProvider, worldPositionStore);
                        await worldPositionBridge.StartAsync(cancellationToken).ConfigureAwait(false);
                    }

                    if (scope.MonsterTelemetryProvider is { } monsterProvider)
                    {
                        monsterBridge = new MonsterTelemetryBridge(session.SessionId, monsterProvider, monsterTelemetryStore);
                        await monsterBridge.StartAsync(cancellationToken).ConfigureAwait(false);
                    }

                    lock (gate)
                    {
                        ObjectDisposedException.ThrowIf(disposed, this);
                        active.Add(session.SessionId, new ActiveTelemetry(context, scope, characterBridge,
                            inventoryBridges, partyBridges, petBridges, trainingBridge, monsterBridge, worldPositionBridge));
                    }
                    SetStatus(session.SessionId, ClientTelemetryState.Active, "Client telemetry is active.");
                    scope = null;
                    characterBridge = null;
                    inventoryBridges = [];
                    partyBridges = [];
                    petBridges = [];
                    trainingBridge = null;
                    monsterBridge = null;
                    worldPositionBridge = null;
                }
                catch (Exception exception)
                {
                    var diagnostic = DescribeStartupFailure(exception);
                    SetStatus(session.SessionId, ClientTelemetryState.Failed,
                        diagnostic.Message, diagnostic.Code);
                    if (skillStarted) skillManager.Stop(session.SessionId);
                    foreach (var bridge in inventoryBridges) bridge.Dispose();
                    foreach (var bridge in partyBridges) bridge.Dispose();
                    foreach (var bridge in petBridges) bridge.Dispose();
                    trainingBridge?.Dispose();
                    monsterBridge?.Dispose();
                    worldPositionBridge?.Dispose();
                    characterBridge?.Dispose();
                    scope?.Dispose();
                    // Adapter failures are isolated to this process; cancellation still propagates.
                    if (cancellationToken.IsCancellationRequested)
                        throw;
                }
            }
        }
        finally
        {
            reconcileGate.Release();
        }
    }

    private static (string Code, string Message) DescribeStartupFailure(Exception exception) => exception switch
    {
        TimeoutException => ("ADAPTER_TIMEOUT", "Adapter startup timed out."),
        UnauthorizedAccessException => ("ACCESS_DENIED", "Adapter could not access a required resource."),
        NotSupportedException => ("NOT_SUPPORTED", "Adapter does not support the requested startup operation."),
        InvalidOperationException => ("INVALID_STATE", "Adapter reported an invalid startup state."),
        OperationCanceledException => ("STARTUP_CANCELLED", "Adapter startup was cancelled."),
        _ => ("ADAPTER_START_FAILED", "Adapter failed to start; raw exception details were withheld.")
    };

    private static bool SameCompatibility(ClientSessionTelemetryContext existing, VerifiedClientProcessSession next) =>
        string.Equals(existing.ClientVersion, next.ClientVersion, StringComparison.OrdinalIgnoreCase) &&
        string.Equals(existing.ServerName, next.ServerName, StringComparison.OrdinalIgnoreCase) &&
        existing.Process.ProcessId == next.Process.ProcessId &&
        existing.Process.StartTime == next.Process.StartTime;

    private void Stop(Guid sessionId)
    {
        ActiveTelemetry? item;
        lock (gate)
            if (!active.Remove(sessionId, out item) || item is null)
                return;

        SetStatus(sessionId, ClientTelemetryState.Stopped, "Client telemetry session stopped.");
        characterStore.Clear(sessionId);
        skillManager.Stop(sessionId);
        foreach (var bridge in item.InventoryBridges) bridge.Dispose();
        foreach (var bridge in item.PartyBridges) bridge.Dispose();
        foreach (var bridge in item.PetBridges) bridge.Dispose();
        item.TrainingBridge?.Dispose();
        item.MonsterBridge?.Dispose();
        item.WorldPositionBridge?.Dispose();
        item.CharacterBridge?.Dispose();
        item.Scope.Dispose();
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
        }

        processRegistry.SessionsChanged -= OnSessionsChanged;
        reconcileGate.Wait();
        try
        {
            Guid[] ids;
            lock (gate) ids = active.Keys.ToArray();
            foreach (var id in ids) Stop(id);
        }
        finally
        {
            reconcileGate.Release();
            reconcileGate.Dispose();
        }
    }

    private sealed record ActiveTelemetry(
        ClientSessionTelemetryContext Context,
        IClientSessionTelemetrySession Scope,
        CharacterSessionBridge? CharacterBridge,
        IReadOnlyList<InventorySessionBridge> InventoryBridges,
        IReadOnlyList<PartySessionBridge> PartyBridges,
        IReadOnlyList<PetSessionBridge> PetBridges,
        CharacterTrainingTelemetryBridge? TrainingBridge,
        MonsterTelemetryBridge? MonsterBridge,
        CharacterWorldPositionBridge? WorldPositionBridge);
}
