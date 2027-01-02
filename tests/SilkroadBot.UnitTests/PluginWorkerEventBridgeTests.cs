using SilkroadBot.Application.Connections;
using SilkroadBot.Application.Inventory;
using SilkroadBot.Application.Party;
using SilkroadBot.Application.Pets;
using SilkroadBot.Application.Plugins;
using SilkroadBot.Application.Plugins.Events;
using SilkroadBot.Application.Plugins.Runtime;

namespace SilkroadBot.UnitTests;

public sealed class PluginWorkerEventBridgeTests
{
    [Fact]
    public async Task Attach_DeliversOnlyEventsWithExplicitlyGrantedPermissions()
    {
        var grants = new PluginPermissionGrantStore();
        grants.Grant("sample.plugin", PluginPermission.CharacterRead);
        var dispatcher = new PluginEventDispatcher(grants);
        var bridge = new PluginWorkerEventBridge(dispatcher);
        var worker = new FakeWorkerSession("sample.plugin");

        using var subscriptions = bridge.Attach(worker);

        await dispatcher.PublishAsync(new CharacterSessionChangedEvent(
            Guid.NewGuid(),
            new CharacterSessionSnapshot(
                ClientLoginState.LoggedIn,
                "TestCharacter",
                "TestServer",
                DateTimeOffset.UtcNow)));

        var skillSnapshot = CreateSkillSnapshot();
        await dispatcher.PublishAsync(new CharacterSkillsChangedEvent(Guid.NewGuid(), skillSnapshot));

        Assert.Single(worker.Events);
        Assert.IsType<CharacterSessionChangedEvent>(worker.Events[0]);
    }

    [Fact]
    public async Task Attach_StopsDeliveryImmediatelyWhenPermissionIsRevoked()
    {
        var grants = new PluginPermissionGrantStore();
        grants.Grant("sample.plugin", PluginPermission.CharacterRead);
        var dispatcher = new PluginEventDispatcher(grants);
        var bridge = new PluginWorkerEventBridge(dispatcher);
        var worker = new FakeWorkerSession("sample.plugin");

        using var subscriptions = bridge.Attach(worker);
        grants.Revoke("sample.plugin", PluginPermission.CharacterRead);

        await dispatcher.PublishAsync(new CharacterSessionChangedEvent(
            Guid.NewGuid(),
            new CharacterSessionSnapshot(
                ClientLoginState.NotLoggedIn,
                null,
                "TestServer",
                DateTimeOffset.UtcNow)));

        Assert.Empty(worker.Events);
    }

    [Fact]
    public async Task Attach_StopsDeliveringAfterSubscriptionDisposed()
    {
        var grants = new PluginPermissionGrantStore();
        grants.Grant("sample.plugin", PluginPermission.CharacterRead);
        var dispatcher = new PluginEventDispatcher(grants);
        var bridge = new PluginWorkerEventBridge(dispatcher);
        var worker = new FakeWorkerSession("sample.plugin");

        var subscriptions = bridge.Attach(worker);
        subscriptions.Dispose();
        subscriptions.Dispose();

        await dispatcher.PublishAsync(new CharacterSessionChangedEvent(
            Guid.NewGuid(),
            new CharacterSessionSnapshot(
                ClientLoginState.NotLoggedIn,
                null,
                "TestServer",
                DateTimeOffset.UtcNow)));

        Assert.Empty(worker.Events);
    }

    [Fact]
    public async Task Attach_DeliversSkillsWhenSkillsPermissionIsGranted()
    {
        var grants = new PluginPermissionGrantStore();
        grants.Grant("sample.plugin", PluginPermission.SkillsRead);
        var dispatcher = new PluginEventDispatcher(grants);
        var bridge = new PluginWorkerEventBridge(dispatcher);
        var worker = new FakeWorkerSession("sample.plugin");

        using var subscriptions = bridge.Attach(worker);
        await dispatcher.PublishAsync(new CharacterSkillsChangedEvent(Guid.NewGuid(), CreateSkillSnapshot()));

        Assert.Single(worker.Events);
        Assert.IsType<CharacterSkillsChangedEvent>(worker.Events[0]);
    }

    [Fact]
    public async Task Attach_DeliversInventoryPartyAndPetEventsOnlyWithTheirOwnGrants()
    {
        var grants = new PluginPermissionGrantStore();
        grants.Grant("sample.plugin", PluginPermission.InventoryRead);
        grants.Grant("sample.plugin", PluginPermission.PartyRead);
        grants.Grant("sample.plugin", PluginPermission.PetsRead);
        var dispatcher = new PluginEventDispatcher(grants);
        var bridge = new PluginWorkerEventBridge(dispatcher);
        var worker = new FakeWorkerSession("sample.plugin");
        using var subscriptions = bridge.Attach(worker);
        var sessionId = Guid.NewGuid();
        var capturedAt = DateTimeOffset.UtcNow;

        await dispatcher.PublishAsync(new InventoryChangedEvent(
            sessionId, new InventorySnapshot("Hero", 10, [], capturedAt)));
        await dispatcher.PublishAsync(new PartyChangedEvent(
            sessionId, new PartySnapshot("Hero", [], capturedAt)));
        await dispatcher.PublishAsync(new PetsChangedEvent(
            sessionId, new PetSnapshot("Hero", [], capturedAt)));

        Assert.Collection(worker.Events,
            item => Assert.IsType<InventoryChangedEvent>(item),
            item => Assert.IsType<PartyChangedEvent>(item),
            item => Assert.IsType<PetsChangedEvent>(item));
    }

    private static SilkroadBot.Application.Skills.CharacterSkillSnapshot CreateSkillSnapshot() =>
        new("TestCharacter", [], DateTimeOffset.UtcNow);

    private sealed class FakeWorkerSession(string pluginId) : IPluginWorkerSession
    {
        public string PluginId { get; } = pluginId;
        public bool HasExited => false;
        public List<PluginEvent> Events { get; } = [];

        public void SetRequestHandler(Func<PluginIpcEnvelope, CancellationToken, ValueTask<PluginIpcEnvelope>> handler) { }

        public ValueTask SendEventAsync(PluginEvent pluginEvent, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Events.Add(pluginEvent);
            return ValueTask.CompletedTask;
        }

        public ValueTask SendShutdownAsync(CancellationToken cancellationToken = default) => ValueTask.CompletedTask;
        public Task WaitForExitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Kill() { }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
