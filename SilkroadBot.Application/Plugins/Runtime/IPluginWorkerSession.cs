using SilkroadBot.Application.Plugins.Events;

namespace SilkroadBot.Application.Plugins.Runtime;

public interface IPluginWorkerSession : IAsyncDisposable
{
    string PluginId { get; }
    bool HasExited { get; }
    Task WaitForExitAsync(CancellationToken cancellationToken = default);
    void SetRequestHandler(Func<PluginIpcEnvelope, CancellationToken, ValueTask<PluginIpcEnvelope>> handler);
    ValueTask SendEventAsync(PluginEvent pluginEvent, CancellationToken cancellationToken = default);
    ValueTask SendShutdownAsync(CancellationToken cancellationToken = default);
    void Kill();
}
