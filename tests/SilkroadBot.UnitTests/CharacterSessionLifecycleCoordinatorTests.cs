using SilkroadBot.Application.Connections;
using SilkroadBot.Application.Skills;
using SilkroadBot.Application.Inventory;
using SilkroadBot.Application.Party;
using SilkroadBot.Application.Pets;
using SilkroadBot.Application.Tasks;
using SilkroadBot.Application.Navigation;
using SilkroadBot.Domain.Navigation;

namespace SilkroadBot.UnitTests;

public sealed class CharacterSessionLifecycleCoordinatorTests
{
    [Fact]
    public void ProcessExit_ClearsCharacterAndSkillStateForOnlyThatSession()
    {
        var registry = new VerifiedClientProcessSessionRegistry();
        var characterStore = new CharacterSessionStateStore();
        var skillStore = new CharacterSkillStateStore();
        using var skillManager = new CharacterSkillSessionManager(skillStore);
        var inventoryStore = new InventoryStateStore();
        var partyStore = new PartyStateStore();
        var petStore = new PetStateStore();
        using var coordinator = new CharacterSessionLifecycleCoordinator(
            registry, characterStore, skillStore, skillManager, inventoryStore, partyStore, petStore);
        var first = Assert.Single(registry.Refresh([VerifiedClient(101)]));
        var second = Assert.Single(registry.Refresh([VerifiedClient(101), VerifiedClient(202)])
            .Where(x => x.Process.ProcessId == 202));

        characterStore.Publish(first.SessionId, LoggedIn("First"));
        characterStore.Publish(second.SessionId, LoggedIn("Second"));
        skillStore.Publish(first.SessionId, Skills("First"));
        skillStore.Publish(second.SessionId, Skills("Second"));
        inventoryStore.Publish(first.SessionId, new InventorySnapshot("First", 10, [], DateTimeOffset.UtcNow));
        partyStore.Publish(first.SessionId, new PartySnapshot("First", [], DateTimeOffset.UtcNow));
        petStore.Publish(first.SessionId, new PetSnapshot("First", [], DateTimeOffset.UtcNow));

        registry.Refresh([VerifiedClient(202)]);

        Assert.False(characterStore.TryGetCurrent(first.SessionId, out _));
        Assert.False(skillStore.GetSessionIds().Contains(first.SessionId));
        Assert.Null(inventoryStore.GetCurrent(first.SessionId));
        Assert.Null(partyStore.GetCurrent(first.SessionId));
        Assert.Null(petStore.GetCurrent(first.SessionId));
        Assert.Equal("Second", characterStore.GetCurrent(second.SessionId).CharacterName);
        Assert.Equal("Second", skillStore.GetCurrent(second.SessionId)?.CharacterName);
        Assert.DoesNotContain(first.SessionId, coordinator.ActiveSessionIds);
        Assert.Contains(second.SessionId, coordinator.ActiveSessionIds);
    }

    [Fact]
    public void Coordinator_TracksSessionsThatAlreadyExistWhenConstructed()
    {
        var registry = new VerifiedClientProcessSessionRegistry();
        var existing = Assert.Single(registry.Refresh([VerifiedClient(101)]));
        var characterStore = new CharacterSessionStateStore();
        var skillStore = new CharacterSkillStateStore();
        using var skillManager = new CharacterSkillSessionManager(skillStore);

        using var coordinator = new CharacterSessionLifecycleCoordinator(
            registry, characterStore, skillStore, skillManager);

        Assert.Contains(existing.SessionId, coordinator.ActiveSessionIds);
    }

    [Fact]
    public void Dispose_ClearsAllTrackedSessionState()
    {
        var registry = new VerifiedClientProcessSessionRegistry();
        var characterStore = new CharacterSessionStateStore();
        var skillStore = new CharacterSkillStateStore();
        using var skillManager = new CharacterSkillSessionManager(skillStore);
        var navigationStore = new NavigationPlanStateStore();
        var positionStore = new CharacterWorldPositionStateStore();
        var coordinator = new CharacterSessionLifecycleCoordinator(
            registry, characterStore, skillStore, skillManager, navigationPlanStore: navigationStore,
            worldPositionStore: positionStore);
        var session = Assert.Single(registry.Refresh([VerifiedClient(101)]));
        characterStore.Publish(session.SessionId, LoggedIn("Active"));
        skillStore.Publish(session.SessionId, Skills("Active"));
        navigationStore.Publish(new NavigationPlanSnapshot(
            session.SessionId, "route", NavigationRouteStatus.Found, ["A", "B"], 1,
            "Planned", DateTimeOffset.UtcNow));
        positionStore.Publish(session.SessionId,
            new CharacterWorldPositionSnapshot(1, 2, 0, "Test", DateTimeOffset.UtcNow));

        coordinator.Dispose();

        Assert.False(characterStore.TryGetCurrent(session.SessionId, out _));
        Assert.False(skillStore.GetSessionIds().Contains(session.SessionId));
        Assert.Null(navigationStore.Get(session.SessionId));
        Assert.Null(positionStore.GetCurrent(session.SessionId));
        Assert.Empty(coordinator.ActiveSessionIds);
    }

    [Fact]
    public async Task ProcessExit_RequestsCancellationOfActiveTask()
    {
        var registry = new VerifiedClientProcessSessionRegistry();
        var characterStore = new CharacterSessionStateStore();
        var skillStore = new CharacterSkillStateStore();
        using var skillManager = new CharacterSkillSessionManager(skillStore);
        var taskCoordinator = new BotTaskCoordinator();
        using var lifecycle = new CharacterSessionLifecycleCoordinator(
            registry, characterStore, skillStore, skillManager, taskCoordinator: taskCoordinator);
        var session = Assert.Single(registry.Refresh([VerifiedClient(303)]));
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        taskCoordinator.Start(session.SessionId, new CancellationTask(started));
        await started.Task;
        registry.Refresh([]);

        var deadline = DateTimeOffset.UtcNow.AddSeconds(5);
        while (DateTimeOffset.UtcNow < deadline &&
               taskCoordinator.GetSnapshot(session.SessionId)?.State is not BotTaskState.Cancelled)
            await Task.Delay(10);

        Assert.Equal(BotTaskState.Cancelled, taskCoordinator.GetSnapshot(session.SessionId)?.State);
    }

    [Fact]
    public void ProcessExit_ClearsWorldPositionForEndedSession()
    {
        var registry = new VerifiedClientProcessSessionRegistry();
        var characterStore = new CharacterSessionStateStore();
        var skillStore = new CharacterSkillStateStore();
        using var skillManager = new CharacterSkillSessionManager(skillStore);
        var positionStore = new CharacterWorldPositionStateStore();
        using var lifecycle = new CharacterSessionLifecycleCoordinator(
            registry, characterStore, skillStore, skillManager, worldPositionStore: positionStore);
        var session = Assert.Single(registry.Refresh([VerifiedClient(405)]));
        positionStore.Publish(session.SessionId,
            new CharacterWorldPositionSnapshot(10, 20, 0, "Test", DateTimeOffset.UtcNow));

        registry.Refresh([]);

        Assert.Null(positionStore.GetCurrent(session.SessionId));
    }

    [Fact]
    public void ProcessExit_ClearsNavigationPlanForEndedSession()
    {
        var registry = new VerifiedClientProcessSessionRegistry();
        var characterStore = new CharacterSessionStateStore();
        var skillStore = new CharacterSkillStateStore();
        using var skillManager = new CharacterSkillSessionManager(skillStore);
        var navigationStore = new NavigationPlanStateStore();
        using var lifecycle = new CharacterSessionLifecycleCoordinator(
            registry, characterStore, skillStore, skillManager, navigationPlanStore: navigationStore);
        var session = Assert.Single(registry.Refresh([VerifiedClient(404)]));
        navigationStore.Publish(new NavigationPlanSnapshot(
            session.SessionId, "route", NavigationRouteStatus.Found, ["A", "B"], 1,
            "Planned", DateTimeOffset.UtcNow));

        registry.Refresh([]);

        Assert.Null(navigationStore.Get(session.SessionId));
    }

    private sealed class CancellationTask(TaskCompletionSource started) : IBotTask
    {
        public string Id => "test-cancellation";
        public async Task ExecuteAsync(BotTaskContext context, IProgress<BotTaskProgress> progress,
            CancellationToken cancellationToken)
        {
            started.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        }
    }

    private static GameClientSessionResult VerifiedClient(int processId) =>
        new(GameClientSessionState.Verified, new GameClientInfo
        {
            ProcessId = processId,
            ProcessName = "sro_client",
            ExecutablePath = Path.Combine(Path.GetTempPath(), $"sro_client_{processId}.exe"),
            StartTime = new DateTime(2027, 1, 2, 10, 0, 0, DateTimeKind.Utc),
            Sha256 = $"HASH{processId}"
        }, "Verified", "DuckRoad", "1.611");

    private static CharacterSessionSnapshot LoggedIn(string name) =>
        new(ClientLoginState.LoggedIn, name, "DuckRoad", DateTimeOffset.UtcNow);

    private static CharacterSkillSnapshot Skills(string name) =>
        new(name, [new CharacterSkill(1, 1)], DateTimeOffset.UtcNow);
}
