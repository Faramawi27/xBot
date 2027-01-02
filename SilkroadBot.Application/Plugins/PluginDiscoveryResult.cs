namespace SilkroadBot.Application.Plugins;

public sealed record PluginDiscoveryIssue(string DirectoryName, string Message);

public sealed record PluginDiscoveryResult(
    IReadOnlyList<PluginDescriptor> Plugins,
    IReadOnlyList<PluginDiscoveryIssue> Issues);
