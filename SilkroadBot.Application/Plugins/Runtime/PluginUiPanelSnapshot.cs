namespace SilkroadBot.Application.Plugins.Runtime;

public sealed record PluginUiPanelItem(string Label, string Value);

public sealed record PluginUiPanelAction(string Id, string Label);

public sealed record PluginUiPanelControl(
    string Id,
    string Label,
    string Type,
    string Value,
    IReadOnlyList<string> Options);

public sealed record PluginUiPanelSnapshot(
    string PluginId,
    string Title,
    string? Description,
    IReadOnlyList<PluginUiPanelItem> Items,
    IReadOnlyList<PluginUiPanelAction> Actions,
    IReadOnlyList<PluginUiPanelControl> Controls,
    DateTimeOffset UpdatedAt);
