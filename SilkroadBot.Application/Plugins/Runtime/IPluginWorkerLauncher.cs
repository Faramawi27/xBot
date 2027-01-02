using SilkroadBot.Application.Plugins;

namespace SilkroadBot.Application.Plugins.Runtime;

public interface IPluginWorkerLauncher
{
    ValueTask<IPluginWorkerSession> LaunchAsync(
        PluginDescriptor plugin,
        CancellationToken cancellationToken = default);
}
