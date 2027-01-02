namespace SilkroadBot.Application.Plugins.Runtime;

public sealed record PluginWorkerStatus(
    string PluginId,
    PluginWorkerState State,
    DateTimeOffset UpdatedAt,
    string? ErrorCode = null);
