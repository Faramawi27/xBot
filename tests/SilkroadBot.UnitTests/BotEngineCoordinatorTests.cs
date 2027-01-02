using SilkroadBot.Application.Runtime;

namespace SilkroadBot.UnitTests;

public sealed class BotEngineCoordinatorTests
{
    [Fact]
    public async Task PrepareAndStart_RequiresExplicitStart_AndStopsInReverseOrder()
    {
        var calls = new List<string>();
        var first = new FakeModule("first", calls);
        var second = new FakeModule("second", calls);
        await using var engine = new BotEngineCoordinator([first, second]);
        var id = Guid.NewGuid();
        var options = Options(id);

        var prepared = await engine.PrepareAsync(options);
        Assert.True(prepared.Succeeded);
        Assert.Equal(BotEngineState.Ready, prepared.Snapshot.State);
        Assert.Equal(new[] { "init:first", "init:second" }, calls);

        var started = await engine.StartAsync(id);
        Assert.True(started.Succeeded);
        Assert.Equal(BotEngineState.Running, started.Snapshot.State);
        var stopped = await engine.StopAsync(id);
        Assert.True(stopped.Succeeded);
        Assert.Equal(BotEngineState.Stopped, stopped.Snapshot.State);
        Assert.Equal(new[] { "init:first", "init:second", "start:first", "start:second", "stop:second", "stop:first" }, calls);
    }

    [Fact]
    public async Task PrepareAsync_RollsBackWhenRequiredModuleFails()
    {
        var calls = new List<string>();
        var initialized = new FakeModule("initialized", calls);
        var failing = new FakeModule("failing", calls, failInitialize: true);
        await using var engine = new BotEngineCoordinator([initialized, failing]);

        var result = await engine.PrepareAsync(Options(Guid.NewGuid()));

        Assert.False(result.Succeeded);
        Assert.Equal("MODULE_INITIALIZATION_FAILED", result.Code);
        Assert.Equal(BotEngineState.Faulted, result.Snapshot.State);
        Assert.Contains("stop:initialized", calls);
    }

    [Fact]
    public async Task StartAsync_RollsBackAlreadyStartedModulesWhenLaterModuleFails()
    {
        var calls = new List<string>();
        var first = new FakeModule("first", calls);
        var failing = new FakeModule("failing", calls, failStart: true);
        await using var engine = new BotEngineCoordinator([first, failing]);
        var id = Guid.NewGuid();
        await engine.PrepareAsync(Options(id));

        var result = await engine.StartAsync(id);

        Assert.False(result.Succeeded);
        Assert.Equal("MODULE_START_FAILED", result.Code);
        Assert.Equal(BotEngineState.Faulted, result.Snapshot.State);
        Assert.Contains("stop:first", calls);
    }

    [Fact]
    public async Task OptionalInitializationFailureDoesNotBlockReadyState()
    {
        var calls = new List<string>();
        var optional = new FakeModule("optional", calls, required: false, failInitialize: true);
        await using var engine = new BotEngineCoordinator([optional]);

        var result = await engine.PrepareAsync(Options(Guid.NewGuid()));

        Assert.True(result.Succeeded);
        Assert.Equal(BotEngineState.Ready, result.Snapshot.State);
    }

    [Fact]
    public async Task PrepareAsync_RejectsIncompleteSessionIdentity()
    {
        await using var engine = new BotEngineCoordinator([]);
        var result = await engine.PrepareAsync(new BotEngineSessionOptions(Guid.Empty, "", "", ""));

        Assert.False(result.Succeeded);
        Assert.Equal("INVALID_SESSION", result.Code);
    }


    [Fact]
    public async Task GetSnapshot_CanBeReadConcurrentlyWithLifecycleChanges()
    {
        var module = new DelayedModule();
        await using var engine = new BotEngineCoordinator([module]);
        var id = Guid.NewGuid();
        var prepare = engine.PrepareAsync(Options(id));
        var readers = Task.Run(() =>
        {
            for (var i = 0; i < 1000; i++)
                _ = engine.GetSnapshot(id);
        });

        module.Release.TrySetResult();
        await prepare;
        await readers;
        var started = await engine.StartAsync(id);
        Assert.True(started.Succeeded);
        Assert.Equal(BotEngineState.Running, engine.GetSnapshot(id)?.State);
    }

    private static BotEngineSessionOptions Options(Guid id) =>
        new(id, "silkroad-client-1.611", "1.611", "duckroad");


    private sealed class DelayedModule : IBotEngineModule
    {
        public string Id => "delayed";
        public bool IsRequired => true;
        public TaskCompletionSource Release { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async Task InitializeAsync(BotEngineSessionOptions session, CancellationToken cancellationToken) =>
            await Release.Task.WaitAsync(cancellationToken);
        public Task StartAsync(BotEngineSessionOptions session, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task StopAsync(BotEngineSessionOptions session, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class FakeModule(
        string id,
        List<string> calls,
        bool required = true,
        bool failInitialize = false,
        bool failStart = false) : IBotEngineModule
    {
        public string Id => id;
        public bool IsRequired => required;
        public Task InitializeAsync(BotEngineSessionOptions session, CancellationToken cancellationToken)
        {
            calls.Add("init:" + id);
            return failInitialize ? Task.FromException(new InvalidOperationException()) : Task.CompletedTask;
        }
        public Task StartAsync(BotEngineSessionOptions session, CancellationToken cancellationToken)
        {
            calls.Add("start:" + id);
            return failStart ? Task.FromException(new InvalidOperationException()) : Task.CompletedTask;
        }
        public Task StopAsync(BotEngineSessionOptions session, CancellationToken cancellationToken)
        {
            calls.Add("stop:" + id);
            return Task.CompletedTask;
        }
    }
}
