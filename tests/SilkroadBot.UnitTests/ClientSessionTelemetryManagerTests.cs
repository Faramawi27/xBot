using SilkroadBot.Application.Clients;
using SilkroadBot.Application.Connections;
using SilkroadBot.Application.Skills;
using SilkroadBot.Application.Navigation;

namespace SilkroadBot.UnitTests;

public sealed class ClientSessionTelemetryManagerTests
{
    [Fact]
    public async Task ReconcileAsync_CreatesOneIsolatedScopePerVerifiedProcess()
    {
        var registry = new VerifiedClientProcessSessionRegistry();
        var characterStore = new CharacterSessionStateStore();
        var skillStore = new CharacterSkillStateStore();
        using var skillManager = new CharacterSkillSessionManager(skillStore);
        var factory = new FakeFactory();
        var adapterRegistry = new ClientAdapterRegistry([factory]);
        using var manager = new ClientSessionTelemetryManager(
            registry, adapterRegistry, characterStore, skillManager);

        registry.Refresh([Verified(1001), Verified(1002)]);
        await manager.ReconcileAsync();

        Assert.Equal(2, manager.ActiveSessionIds.Count);
        Assert.Equal(2, factory.Created.Count);
        Assert.Equal(2, factory.Created.Select(x => x.Context.SessionId).Distinct().Count());
        Assert.All(factory.Created, item => Assert.NotEqual(Guid.Empty, item.Context.SessionId));
        Assert.Equal(2, skillManager.ActiveSessionIds.Count);
    }

    [Fact]
    public async Task ReconcileAsync_ProcessExit_DisposesOnlyRemovedProcessScope()
    {
        var registry = new VerifiedClientProcessSessionRegistry();
        var characterStore = new CharacterSessionStateStore();
        var skillStore = new CharacterSkillStateStore();
        using var skillManager = new CharacterSkillSessionManager(skillStore);
        var factory = new FakeFactory();
        using var manager = new ClientSessionTelemetryManager(
            registry, new ClientAdapterRegistry([factory]), characterStore, skillManager);

        var sessions = registry.Refresh([Verified(1001), Verified(1002)]);
        await manager.ReconcileAsync();
        var removedId = sessions.Single(x => x.Process.ProcessId == 1001).SessionId;
        var retainedId = sessions.Single(x => x.Process.ProcessId == 1002).SessionId;
        characterStore.Publish(removedId, LoggedIn("Removed"));
        characterStore.Publish(retainedId, LoggedIn("Retained"));
        skillStore.Publish(removedId, Skills("Removed"));
        skillStore.Publish(retainedId, Skills("Retained"));

        registry.Refresh([Verified(1002)]);
        await manager.ReconcileAsync();

        Assert.DoesNotContain(removedId, manager.ActiveSessionIds);
        Assert.Contains(retainedId, manager.ActiveSessionIds);
        Assert.False(characterStore.TryGetCurrent(removedId, out _));
        Assert.False(skillStore.GetSessionIds().Contains(removedId));
        Assert.Equal("Retained", characterStore.GetCurrent(retainedId).CharacterName);
        Assert.Equal("Retained", skillStore.GetCurrent(retainedId)?.CharacterName);
        Assert.True(factory.Created.Single(x => x.Context.SessionId == removedId).IsDisposed);
        Assert.False(factory.Created.Single(x => x.Context.SessionId == retainedId).IsDisposed);
    }

    [Fact]
    public async Task ReconcileAsync_UnsupportedAdapter_DoesNotCreateTelemetryOrClaimLogin()
    {
        var registry = new VerifiedClientProcessSessionRegistry();
        var characterStore = new CharacterSessionStateStore();
        var skillStore = new CharacterSkillStateStore();
        using var skillManager = new CharacterSkillSessionManager(skillStore);
        var factory = new FakeFactory();
        using var manager = new ClientSessionTelemetryManager(
            registry, new ClientAdapterRegistry([factory]), characterStore, skillManager);

        var session = Assert.Single(registry.Refresh([Verified(1001, "1.999")]));
        await manager.ReconcileAsync();

        Assert.Empty(manager.ActiveSessionIds);
        Assert.Empty(factory.Created);
        Assert.Equal(ClientLoginState.Unknown, characterStore.GetCurrent(session.SessionId).LoginState);
        Assert.Equal(ClientTelemetryState.Unsupported, manager.GetStatus(session.SessionId)?.State);
    }

    [Fact]
    public async Task ReconcileAsync_FactoryFailure_ReportsFailedStatusWithoutClaimingActive()
    {
        var registry = new VerifiedClientProcessSessionRegistry();
        var characterStore = new CharacterSessionStateStore();
        var skillStore = new CharacterSkillStateStore();
        using var skillManager = new CharacterSkillSessionManager(skillStore);
        var factory = new FakeFactory { FailOnCreate = true };
        using var manager = new ClientSessionTelemetryManager(
            registry, new ClientAdapterRegistry([factory]), characterStore, skillManager);

        var session = Assert.Single(registry.Refresh([Verified(1001)]));
        await manager.ReconcileAsync();

        Assert.Empty(manager.ActiveSessionIds);
        Assert.Equal(ClientTelemetryState.Failed, manager.GetStatus(session.SessionId)?.State);
        var status = manager.GetStatus(session.SessionId);
        Assert.Equal("INVALID_STATE", status?.ErrorCode);
        Assert.DoesNotContain("private-server-secret", status?.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("test factory failure", status?.Message, StringComparison.Ordinal);
        Assert.Equal(ClientLoginState.Unknown, characterStore.GetCurrent(session.SessionId).LoginState);
    }

    [Fact]
    public async Task ReconcileAsync_WiresOptionalWorldPositionProvider_AndClearsItOnProcessExit()
    {
        var registry = new VerifiedClientProcessSessionRegistry();
        var characterStore = new CharacterSessionStateStore();
        var skillStore = new CharacterSkillStateStore();
        using var skillManager = new CharacterSkillSessionManager(skillStore);
        var positionStore = new CharacterWorldPositionStateStore();
        var provider = new FakeWorldPositionProvider();
        var factory = new FakeFactory { PositionProvider = provider };
        using var manager = new ClientSessionTelemetryManager(
            registry, new ClientAdapterRegistry([factory]), characterStore, skillManager,
            worldPositionStore: positionStore);

        var session = Assert.Single(registry.Refresh([Verified(1001)]));
        await manager.ReconcileAsync();
        provider.Publish(new CharacterWorldPositionSnapshot(12.5, 22.25, 0, "Test", DateTimeOffset.UtcNow));

        Assert.Equal(12.5, positionStore.GetCurrent(session.SessionId)?.X);
        registry.Refresh([]);
        await manager.ReconcileAsync();
        Assert.Null(positionStore.GetCurrent(session.SessionId));
    }

    private static GameClientSessionResult Verified(int processId, string version = "1.611") =>
        new(GameClientSessionState.Verified, new GameClientInfo
        {
            ProcessId = processId,
            ProcessName = "sro_client",
            ExecutablePath = Path.Combine(Path.GetTempPath(), $"sro_client_{processId}.exe"),
            StartTime = new DateTime(2027, 1, 2, 10, 0, 0, DateTimeKind.Utc),
            Sha256 = $"HASH{processId}"
        }, "Verified", "TestServer", version);

    private static CharacterSessionSnapshot LoggedIn(string name) =>
        new(ClientLoginState.LoggedIn, name, "TestServer", DateTimeOffset.UtcNow);

    private static CharacterSkillSnapshot Skills(string name) =>
        new(name, [new CharacterSkill(1, 1)], DateTimeOffset.UtcNow);

    private sealed class FakeFactory : IClientAdapter, IClientSessionTelemetryFactory
    {
        public string Id => "test-session-telemetry";
        public string DisplayName => "Test session telemetry";
        public string ClientVersion => "1.611";
        public bool SupportsClientVersion(string clientVersion) =>
            string.Equals(clientVersion?.Trim(), ClientVersion, StringComparison.OrdinalIgnoreCase);
        public List<FakeScope> Created { get; } = [];
        public bool FailOnCreate { get; init; }
        public ICharacterWorldPositionProvider? PositionProvider { get; init; }

        public IClientSessionTelemetrySession CreateSession(ClientSessionTelemetryContext context)
        {
            if (FailOnCreate) throw new InvalidOperationException("test factory failure: private-server-secret");
            var scope = new FakeScope(context) { WorldPositionProvider = PositionProvider };
            Created.Add(scope);
            return scope;
        }
    }

    private sealed class FakeScope(ClientSessionTelemetryContext context) : IClientSessionTelemetrySession
    {
        public ClientSessionTelemetryContext Context { get; } = context;
        public bool IsDisposed { get; private set; }
        public ICharacterSessionProvider? CharacterSessionProvider { get; } = new FakeCharacterProvider();
        public ICharacterSkillProvider? CharacterSkillProvider { get; } = new FakeSkillProvider();
        public ICharacterWorldPositionProvider? WorldPositionProvider { get; init; }

        public void Dispose() => IsDisposed = true;
    }

    private sealed class FakeWorldPositionProvider : ICharacterWorldPositionProvider
    {
        public event Action<CharacterWorldPositionSnapshot?>? PositionChanged;
        public Task<CharacterWorldPositionSnapshot?> GetCurrentPositionAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<CharacterWorldPositionSnapshot?>(null);
        public void Publish(CharacterWorldPositionSnapshot snapshot) => PositionChanged?.Invoke(snapshot);
    }

    private sealed class FakeCharacterProvider : ICharacterSessionProvider
    {
        private Action<CharacterSessionSnapshot>? snapshotChanged;
        public event Action<CharacterSessionSnapshot>? SnapshotChanged
        {
            add => snapshotChanged += value;
            remove => snapshotChanged -= value;
        }
        public Task<CharacterSessionSnapshot?> GetCurrentSnapshotAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<CharacterSessionSnapshot?>(null);
    }

    private sealed class FakeSkillProvider : ICharacterSkillProvider
    {
        private Action<CharacterSkillSnapshot>? snapshotChanged;
        public event Action<CharacterSkillSnapshot>? SnapshotChanged
        {
            add => snapshotChanged += value;
            remove => snapshotChanged -= value;
        }
        public Task<CharacterSkillSnapshot?> GetCurrentSnapshotAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<CharacterSkillSnapshot?>(null);
    }
}
