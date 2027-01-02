namespace SilkroadBot.Application.Plugins.Runtime;

public sealed record PluginUiPanelItem(string Label, string Value);

public sealed record PluginUiPanelSnapshot(
    string PluginId,
    string Title,
    string? Description,
    IReadOnlyList<PluginUiPanelItem> Items,
    DateTimeOffset UpdatedAt);
