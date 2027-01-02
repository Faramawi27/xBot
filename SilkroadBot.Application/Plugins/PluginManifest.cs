namespace SilkroadBot.Application.Plugins;

/// <summary>Declarative metadata for a Python plugin; it does not execute the plugin.</summary>
public sealed record PluginManifest(
    string Id,
    string Name,
    string Version,
    string ApiVersion,
    string EntryPoint,
    IReadOnlyList<string> Permissions);
