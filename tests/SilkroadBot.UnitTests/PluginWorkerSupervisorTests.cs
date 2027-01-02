using SilkroadBot.Application.Plugins;
using SilkroadBot.Application.Plugins.Runtime;
using SilkroadBot.Application.Plugins.Events;
using SilkroadBot.Application.Connections;

namespace SilkroadBot.UnitTests;

public sealed class PluginWorkerSupervisorTests
{
    [Fact]
    public async Task StartAsync_TracksReadyWorkerAfterLauncherHandshake()
    {
        var session = new FakeSession("sample.plugin", exitOnShutdown: true);
        var supervisor = new PluginWorkerSupervisor(new FakeLauncher(session));

        var status = await supervisor.StartAsync(CreatePlugin());

        Assert.Equal(PluginWorkerState.Ready, status.State);
        Assert.Equal(PluginWorkerState.Ready, supervisor.GetStatus("sample.plugin")?.State);
        Assert.Single(supervisor.GetStatuses());
    }

    [Fact]
    public async Task StartAsync_AttachesGrantedEventsAndStopDetachesThem()
    {
        var grants = new PluginPermissionGrantStore();
        grants.Grant("sample.plugin", PluginPermission.CharacterRead);
        var dispatcher = new PluginEventDispatcher(grants);
        var bridge = new PluginWorkerEventBridge(dispatcher);
        var session = new FakeSession("sample.plugin", exitOnShutdown: true);
        var supervisor = new PluginWorkerSupervisor(new FakeLauncher(session), eventBridge: bridge);
        await supervisor.StartAsync(CreatePlugin());

        await dispatcher.PublishAsync(new CharacterSessionChangedEvent(
            Guid.NewGuid(),
            new CharacterSessionSnapshot(
                ClientLoginState.NotLoggedIn,
                null,
                "TestServer",
                DateTimeOffset.UtcNow)));
        Assert.Single(session.Events);

        await supervisor.StopAsync("sample.plugin");
        await dispatcher.PublishAsync(new CharacterSessionChangedEvent(
            Guid.NewGuid(),
            new CharacterSessionSnapshot(
                ClientLoginState.NotLoggedIn,
                null,
                "TestServer",
                DateTimeOffset.UtcNow)));

        Assert.Single(session.Events);
    }

    [Fact]
    public async Task StartAsync_RejectsDuplicateWorker()
    {
        var session = new FakeSession("sample.plugin", exitOnShutdown: true);
        var supervisor = new PluginWorkerSupervisor(new FakeLauncher(session));
        await supervisor.StartAsync(CreatePlugin());

        await Assert.ThrowsAsync<InvalidOperationException>(() => supervisor.StartAsync(CreatePlugin()));
    }

    [Fact]
    public async Task StopAsync_SendsShutdownAndTracksStopped()
    {
        var session = new FakeSession("sample.plugin", exitOnShutdown: true);
        var supervisor = new PluginWorkerSupervisor(
            new FakeLauncher(session),
            new PluginWorkerLaunchOptions { GracefulShutdownTimeout = TimeSpan.FromSeconds(1) });
        await supervisor.StartAsync(CreatePlugin());

        await supervisor.StopAsync("sample.plugin");

        Assert.True(session.ShutdownSent);
        Assert.Equal(PluginWorkerState.Stopped, supervisor.GetStatus("sample.plugin")?.State);
        Assert.Equal(1, session.DisposeCount);
    }

    [Fact]
    public async Task StopAsync_KillsWorkerWhenGracefulShutdownTimesOut()
    {
        var session = new FakeSession("sample.plugin", exitOnShutdown: false);
        var supervisor = new PluginWorkerSupervisor(
            new FakeLauncher(session),
            new PluginWorkerLaunchOptions { GracefulShutdownTimeout = TimeSpan.FromMilliseconds(20) });
        await supervisor.StartAsync(CreatePlugin());

        await supervisor.StopAsync("sample.plugin");

        Assert.True(session.ShutdownSent);
        Assert.True(session.Killed);
        Assert.Equal(PluginWorkerState.Stopped, supervisor.GetStatus("sample.plugin")?.State);
    }

    [Fact]
    public async Task StartAsync_ReportsFailureWhenLauncherFails()
    {
        var supervisor = new PluginWorkerSupervisor(new ThrowingLauncher());

        await Assert.ThrowsAsync<InvalidOperationException>(() => supervisor.StartAsync(CreatePlugin()));

        Assert.Equal(PluginWorkerState.Failed, supervisor.GetStatus("sample.plugin")?.State);
        Assert.Equal("WORKER_START_FAILED", supervisor.GetStatus("sample.plugin")?.ErrorCode);
    }

    [Fact]
    public async Task UnexpectedExit_ChangesStatusToStoppedAndDisposesSession()
    {
        var session = new FakeSession("sample.plugin", exitOnShutdown: false);
        var supervisor = new PluginWorkerSupervisor(new FakeLauncher(session));
        await supervisor.StartAsync(CreatePlugin());

        session.ExitUnexpectedly();
        await session.WaitForExitAsync();

        await WaitUntilAsync(() => supervisor.GetStatus("sample.plugin")?.State == PluginWorkerState.Stopped && session.DisposeCount == 1);

        Assert.Equal(1, session.DisposeCount);
    }

    [Fact]
    public async Task StatusSubscriberFailure_DoesNotBreakWorkerLifecycle()
    {
        var session = new FakeSession("sample.plugin", exitOnShutdown: true);
        var supervisor = new PluginWorkerSupervisor(new FakeLauncher(session));
        supervisor.StatusChanged += _ => throw new InvalidOperationException("subscriber failure");

        var started = await supervisor.StartAsync(CreatePlugin());
        await supervisor.StopAsync("sample.plugin");

        Assert.Equal(PluginWorkerState.Ready, started.State);
        Assert.Equal(PluginWorkerState.Stopped, supervisor.GetStatus("sample.plugin")?.State);
    }

    private static PluginDescriptor CreatePlugin() =>
        new(
            Path.GetTempPath(),
            new PluginManifest(
                "sample.plugin",
                "Sample Plugin",
                "1.0.0",
                "1.0",
                "main.py",
                []),
            []);

    private static async Task WaitUntilAsync(Func<bool> predicate)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        while (!predicate())
            await Task.Delay(5, timeout.Token);
    }

    private sealed class FakeLauncher(IPluginWorkerSession session) : IPluginWorkerLauncher
    {
        public ValueTask<IPluginWorkerSession> LaunchAsync(
            PluginDescriptor plugin,
            CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(session);
    }

    private sealed class ThrowingLauncher : IPluginWorkerLauncher
    {
        public ValueTask<IPluginWorkerSession> LaunchAsync(
            PluginDescriptor plugin,
            CancellationToken cancellationToken = default) =>
            ValueTask.FromException<IPluginWorkerSession>(new InvalidOperationException("private launch detail"));
    }

    private sealed class FakeSession(string pluginId, bool exitOnShutdown) : IPluginWorkerSession
    {
        private readonly TaskCompletionSource<bool> _exit = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _disposeCount;

        public string PluginId { get; } = pluginId;
        public bool HasExited => _exit.Task.IsCompleted;
        public bool ShutdownSent { get; private set; }
        public bool Killed { get; private set; }
        public int DisposeCount => Volatile.Read(ref _disposeCount);
        public List<PluginEvent> Events { get; } = [];

        public Task WaitForExitAsync(CancellationToken cancellationToken = default) =>
            _exit.Task.WaitAsync(cancellationToken);

        public void SetRequestHandler(Func<PluginIpcEnvelope, CancellationToken, ValueTask<PluginIpcEnvelope>> handler) { }

        public ValueTask SendEventAsync(PluginEvent pluginEvent, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Events.Add(pluginEvent);
            return ValueTask.CompletedTask;
        }

        public ValueTask SendShutdownAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ShutdownSent = true;
            if (exitOnShutdown)
                _exit.TrySetResult(true);
            return ValueTask.CompletedTask;
        }

        public void Kill()
        {
            Killed = true;
            _exit.TrySetResult(true);
        }

        public ValueTask DisposeAsync()
        {
            Interlocked.Increment(ref _disposeCount);
            return ValueTask.CompletedTask;
        }

        public void ExitUnexpectedly() => _exit.TrySetResult(true);
    }
}
