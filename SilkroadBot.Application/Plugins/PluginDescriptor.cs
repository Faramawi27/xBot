namespace SilkroadBot.Application.Plugins;

/// <summary>A validated plugin folder and its requested, not yet granted, capabilities.</summary>
public sealed record PluginDescriptor(
    string DirectoryPath,
    PluginManifest Manifest,
    IReadOnlyList<PluginPermission> RequestedPermissions);
