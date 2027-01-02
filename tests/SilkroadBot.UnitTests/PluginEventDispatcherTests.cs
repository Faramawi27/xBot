using SilkroadBot.Application.Connections;
using SilkroadBot.Application.Plugins;
using SilkroadBot.Application.Plugins.Events;

namespace SilkroadBot.UnitTests;

public sealed class PluginEventDispatcherTests
{
    [Fact]
    public async Task PublishAsync_DeliversOnlyToSubscribedAndGrantedPlugins()
    {
        var grants = new PluginPermissionGrantStore();
        grants.Grant("reader.plugin", PluginPermission.CharacterRead);
        var dispatcher = new PluginEventDispatcher(grants);
        var received = 0;
        using var subscription = dispatcher.Subscribe(
            "reader.plugin",
            PluginEventContract.CharacterSessionChanged,
            (_, _) =>
            {
                received++;
                return ValueTask.CompletedTask;
            });

        var result = await dispatcher.PublishAsync(CreateSessionEvent());

        Assert.Equal(1, received);
        Assert.Equal(1, result.DeliveredCount);
        Assert.Equal(0, result.FailedCount);
        Assert.Equal(0, result.SkippedPermissionCount);
        Assert.Empty(result.Failures);
    }

    [Fact]
    public void Subscribe_RejectsMissingPermission()
    {
        var dispatcher = new PluginEventDispatcher(new PluginPermissionGrantStore());

        Assert.Throws<UnauthorizedAccessException>(() =>
            dispatcher.Subscribe(
                "unapproved.plugin",
                PluginEventContract.CharacterSessionChanged,
                (_, _) => ValueTask.CompletedTask));
    }

    [Fact]
    public async Task PublishAsync_RechecksPermissionAfterSubscription()
    {
        var grants = new PluginPermissionGrantStore();
        grants.Grant("reader.plugin", PluginPermission.CharacterRead);
        var dispatcher = new PluginEventDispatcher(grants);
        var received = 0;
        using var subscription = dispatcher.Subscribe(
            "reader.plugin",
            PluginEventContract.CharacterSessionChanged,
            (_, _) =>
            {
                received++;
                return ValueTask.CompletedTask;
            });

        grants.Revoke("reader.plugin", PluginPermission.CharacterRead);
        var result = await dispatcher.PublishAsync(CreateSessionEvent());

        Assert.Equal(0, received);
        Assert.Equal(0, result.DeliveredCount);
        Assert.Equal(1, result.SkippedPermissionCount);
    }

    [Fact]
    public async Task PublishAsync_IsolatesHandlerFailureAndContinues()
    {
        var grants = new PluginPermissionGrantStore();
        grants.Grant("broken.plugin", PluginPermission.CharacterRead);
        grants.Grant("healthy.plugin", PluginPermission.CharacterRead);
        var dispatcher = new PluginEventDispatcher(grants);
        var healthyReceived = 0;

        using var broken = dispatcher.Subscribe(
            "broken.plugin",
            PluginEventContract.CharacterSessionChanged,
            (_, _) => ValueTask.FromException(new InvalidOperationException("private exception detail")));
        using var healthy = dispatcher.Subscribe(
            "healthy.plugin",
            PluginEventContract.CharacterSessionChanged,
            (_, _) =>
            {
                healthyReceived++;
                return ValueTask.CompletedTask;
            });

        var result = await dispatcher.PublishAsync(CreateSessionEvent());

        Assert.Equal(1, result.FailedCount);
        Assert.Equal(1, result.DeliveredCount);
        Assert.Equal(1, healthyReceived);
        Assert.Equal("HANDLER_INVALID_STATE", Assert.Single(result.Failures).ErrorCode);
        Assert.DoesNotContain("private exception detail", Assert.Single(result.Failures).ErrorCode);
    }

    [Fact]
    public async Task DisposeSubscription_StopsFutureDelivery()
    {
        var grants = new PluginPermissionGrantStore();
        grants.Grant("reader.plugin", PluginPermission.CharacterRead);
        var dispatcher = new PluginEventDispatcher(grants);
        var received = 0;
        var subscription = dispatcher.Subscribe(
            "reader.plugin",
            PluginEventContract.CharacterSessionChanged,
            (_, _) =>
            {
                received++;
                return ValueTask.CompletedTask;
            });

        subscription.Dispose();
        subscription.Dispose();
        var result = await dispatcher.PublishAsync(CreateSessionEvent());

        Assert.Equal(0, received);
        Assert.Equal(0, result.DeliveredCount);
    }

    [Fact]
    public async Task PublishAsync_PropagatesCallerCancellation()
    {
        var grants = new PluginPermissionGrantStore();
        grants.Grant("reader.plugin", PluginPermission.CharacterRead);
        var dispatcher = new PluginEventDispatcher(grants);
        using var subscription = dispatcher.Subscribe(
            "reader.plugin",
            PluginEventContract.CharacterSessionChanged,
            (_, token) =>
            {
                token.ThrowIfCancellationRequested();
                return ValueTask.CompletedTask;
            });

        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            dispatcher.PublishAsync(CreateSessionEvent(), cancellation.Token));
    }

    private static CharacterSessionChangedEvent CreateSessionEvent() =>
        new(
            Guid.NewGuid(),
            new CharacterSessionSnapshot(
                ClientLoginState.LoggedIn,
                "TestCharacter",
                "TestServer",
                DateTimeOffset.UtcNow));
}
