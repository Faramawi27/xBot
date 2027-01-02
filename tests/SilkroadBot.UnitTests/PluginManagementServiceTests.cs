using SilkroadBot.Application.Plugins;
using System.Text.Json;
using SilkroadBot.Application.Plugins.Runtime;

namespace SilkroadBot.UnitTests;

public sealed class PluginManagementServiceTests
{
    [Fact]
    public async Task StartAsync_RequiresExplicitApprovalForEveryRequestedPermission()
    {
        using var fixture = new PluginFixture();
        var grants = new PluginPermissionGrantStore();
        var session = new FakeSession("sample.test");
        var supervisor = new PluginWorkerSupervisor(new FakeLauncher(session));
        var manager = new PluginManagementService(new PluginManifestDiscovery(), grants, supervisor, fixture.Root);

        var result = manager.Refresh();
        Assert.Single(result.Plugins);

        await Assert.ThrowsAsync<InvalidOperationException>(() => manager.StartAsync("sample.test"));
        Assert.Equal(0, session.StartedCount);

        manager.SetPermission("sample.test", PluginPermission.CharacterRead, true);
        var status = await manager.StartAsync("sample.test");

        Assert.Equal(PluginWorkerState.Ready, status.State);
        Assert.Equal(1, session.StartedCount);
        await manager.StopAsync("sample.test");
    }

    [Fact]
    public void SetPermission_RejectsCapabilitiesNotRequestedByManifest()
    {
        using var fixture = new PluginFixture();
        var manager = new PluginManagementService(
            new PluginManifestDiscovery(),
            new PluginPermissionGrantStore(),
            new PluginWorkerSupervisor(new FakeLauncher(new FakeSession("sample.test"))), fixture.Root);

        manager.Refresh();

        Assert.Throws<InvalidOperationException>(() =>
            manager.SetPermission("sample.test", PluginPermission.SkillsRead, true));
    }



    [Fact]
    public async Task InvokeUiActionAsync_SendsOnlyPublishedActionToRunningWorker()
    {
        using var fixture = new PluginFixture("ui.panel");
        var grants = new PluginPermissionGrantStore();
        grants.Grant("sample.test", PluginPermission.UiPanel);
        var panels = new PluginUiPanelStore();
        using var document = JsonDocument.Parse("""{"title":"Panel","items":[],"actions":[{"id":"refresh","label":"Refresh"}]}""");
        panels.Publish("sample.test", document.RootElement);
        var session = new FakeSession("sample.test");
        var manager = new PluginManagementService(
            new PluginManifestDiscovery(),
            grants,
            new PluginWorkerSupervisor(new FakeLauncher(session)),
            fixture.Root,
            panels);
        manager.Refresh();
        await manager.StartAsync("sample.test");

        await manager.InvokeUiActionAsync("sample.test", "refresh");

        Assert.Equal("refresh", session.LastActionId);
        await manager.StopAsync("sample.test");
    }

    [Fact]
    public void SetPermission_RevokingUiPanelPermissionClearsPublishedPanel()
    {
        using var fixture = new PluginFixture("ui.panel");
        var grants = new PluginPermissionGrantStore();
        grants.Grant("sample.test", PluginPermission.UiPanel);
        var panels = new PluginUiPanelStore();
        using var document = JsonDocument.Parse("""{"title":"Panel","items":[]}""");
        panels.Publish("sample.test", document.RootElement);
        var manager = new PluginManagementService(
            new PluginManifestDiscovery(),
            grants,
            new PluginWorkerSupervisor(new FakeLauncher(new FakeSession("sample.test"))),
            fixture.Root,
            panels);

        manager.Refresh();
        Assert.NotNull(panels.Get("sample.test"));

        Assert.True(manager.SetPermission("sample.test", PluginPermission.UiPanel, false));

        Assert.Null(panels.Get("sample.test"));
    }

    private sealed class PluginFixture : IDisposable
    {
        public string Root { get; } = Path.Combine(Path.GetTempPath(), "xbot-plugin-test-" + Guid.NewGuid().ToString("N"));

        public PluginFixture(string permission = "character.read")
        {
            var plugin = Path.Combine(Root, "sample");
            Directory.CreateDirectory(plugin);
            File.WriteAllText(Path.Combine(plugin, "main.py"), "print('test')");
            File.WriteAllText(Path.Combine(plugin, "plugin.json"),
                $$"""
                {
                  "id": "sample.test",
                  "name": "Sample Test",
                  "version": "1.0.0",
                  "apiVersion": "1.0",
                  "entryPoint": "main.py",
                  "permissions": ["{{permission}}"]
                }
                """);
        }

        public void Dispose()
        {
            try { Directory.Delete(Root, recursive: true); } catch { }
        }
    }

    private sealed class FakeLauncher(IPluginWorkerSession session) : IPluginWorkerLauncher
    {
        public ValueTask<IPluginWorkerSession> LaunchAsync(PluginDescriptor plugin, CancellationToken cancellationToken = default)
        {
            ((FakeSession)session).StartedCount++;
            return ValueTask.FromResult(session);
        }
    }

    private sealed class FakeSession(string pluginId) : IPluginWorkerSession
    {
        private readonly TaskCompletionSource _exit = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public string PluginId { get; } = pluginId;
        public int StartedCount { get; set; }
        public string? LastActionId { get; private set; }
        public ValueTask SendUiActionAsync(string actionId, CancellationToken cancellationToken = default)
        {
            LastActionId = actionId;
            return ValueTask.CompletedTask;
        }
        public bool HasExited => _exit.Task.IsCompleted;
        public Task WaitForExitAsync(CancellationToken cancellationToken = default) => _exit.Task.WaitAsync(cancellationToken);
        public void SetRequestHandler(Func<PluginIpcEnvelope, CancellationToken, ValueTask<PluginIpcEnvelope>> handler) { }
        public ValueTask SendEventAsync(SilkroadBot.Application.Plugins.Events.PluginEvent pluginEvent, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;
        public ValueTask SendShutdownAsync(CancellationToken cancellationToken = default) { _exit.TrySetResult(); return ValueTask.CompletedTask; }
        public void Kill() => _exit.TrySetResult();
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
