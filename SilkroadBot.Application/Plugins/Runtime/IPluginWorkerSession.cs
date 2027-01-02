using SilkroadBot.Application.Plugins.Events;

namespace SilkroadBot.Application.Plugins.Runtime;

public interface IPluginWorkerSession : IAsyncDisposable
{
    string PluginId { get; }
    bool HasExited { get; }
    Task WaitForExitAsync(CancellationToken cancellationToken = default);
    void SetRequestHandler(Func<PluginIpcEnvelope, CancellationToken, ValueTask<PluginIpcEnvelope>> handler);
    ValueTask SendEventAsync(PluginEvent pluginEvent, CancellationToken cancellationToken = default);
    ValueTask SendUiActionAsync(string actionId, CancellationToken cancellationToken = default) =>
        ValueTask.FromException(new NotSupportedException("Plugin UI actions are not supported by this worker session."));
    ValueTask SendUiControlChangedAsync(string controlId, string value, CancellationToken cancellationToken = default) =>
        ValueTask.FromException(new NotSupportedException("Plugin UI controls are not supported by this worker session."));
    ValueTask SendShutdownAsync(CancellationToken cancellationToken = default);
    void Kill();
}
