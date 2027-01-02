using System.Text.Json;

namespace SilkroadBot.Application.Plugins.Runtime;

/// <summary>Stores bounded declarative panels and action definitions published by permission-approved plugins.</summary>
public sealed class PluginUiPanelStore
{
    private const int MaxPanelBytes = 16 * 1024;
    private const int MaxItems = 20;
    private const int MaxActions = 10;
    private readonly object _sync = new();
    private readonly Dictionary<string, PluginUiPanelSnapshot> _panels = new(StringComparer.Ordinal);

    public event Action<PluginUiPanelSnapshot?>? PanelChanged;

    public PluginUiPanelSnapshot? Get(string pluginId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginId);
        lock (_sync)
            return _panels.GetValueOrDefault(pluginId);
    }

    public IReadOnlyList<PluginUiPanelSnapshot> GetAll()
    {
        lock (_sync)
            return _panels.Values.OrderBy(panel => panel.PluginId, StringComparer.Ordinal).ToArray();
    }

    public PluginUiPanelSnapshot Publish(string pluginId, JsonElement panel)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginId);
        if (panel.ValueKind != JsonValueKind.Object ||
            JsonSerializer.SerializeToUtf8Bytes(panel).Length > MaxPanelBytes)
            throw new ArgumentException("Plugin panel must be a bounded JSON object.", nameof(panel));

        var title = ReadString(panel, "title", required: true, maxLength: 80)!;
        var description = ReadString(panel, "description", required: false, maxLength: 500);
        if (!panel.TryGetProperty("items", out var itemsElement) ||
            itemsElement.ValueKind != JsonValueKind.Array ||
            itemsElement.GetArrayLength() > MaxItems)
            throw new ArgumentException("Plugin panel items must be an array containing at most 20 items.", nameof(panel));

        var items = new List<PluginUiPanelItem>();
        foreach (var item in itemsElement.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
                throw new ArgumentException("Each plugin panel item must be an object.", nameof(panel));
            var label = ReadString(item, "label", required: true, maxLength: 80)!;
            var value = ReadString(item, "value", required: true, maxLength: 500)!;
            items.Add(new PluginUiPanelItem(label, value));
        }

        var actions = new List<PluginUiPanelAction>();
        if (panel.TryGetProperty("actions", out var actionsElement))
        {
            if (actionsElement.ValueKind != JsonValueKind.Array || actionsElement.GetArrayLength() > MaxActions)
                throw new ArgumentException("Plugin panel actions must be an array containing at most 10 actions.", nameof(panel));

            var actionIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var action in actionsElement.EnumerateArray())
            {
                if (action.ValueKind != JsonValueKind.Object)
                    throw new ArgumentException("Each plugin panel action must be an object.", nameof(panel));
                var id = ReadString(action, "id", required: true, maxLength: 64)!;
                var label = ReadString(action, "label", required: true, maxLength: 80)!;
                if (!id.All(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '_' or '-'))
                    throw new ArgumentException("Plugin panel action IDs may contain only ASCII letters, digits, dot, underscore, and hyphen.", nameof(panel));
                if (!actionIds.Add(id))
                    throw new ArgumentException("Plugin panel action IDs must be unique.", nameof(panel));
                actions.Add(new PluginUiPanelAction(id, label));
            }
        }

        var snapshot = new PluginUiPanelSnapshot(
            pluginId,
            title,
            description,
            Array.AsReadOnly(items.ToArray()),
            Array.AsReadOnly(actions.ToArray()),
            DateTimeOffset.UtcNow);
        lock (_sync)
            _panels[pluginId] = snapshot;
        Notify(snapshot);
        return snapshot;
    }

    public bool Clear(string pluginId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginId);
        bool removed;
        lock (_sync)
            removed = _panels.Remove(pluginId);
        if (removed)
            Notify(null);
        return removed;
    }

    private static string? ReadString(JsonElement element, string property, bool required, int maxLength)
    {
        if (!element.TryGetProperty(property, out var value))
        {
            if (required)
                throw new ArgumentException($"Plugin panel property '{property}' is required.");
            return null;
        }
        if (value.ValueKind != JsonValueKind.String)
            throw new ArgumentException($"Plugin panel property '{property}' must be a string.");
        var result = value.GetString();
        if (required && string.IsNullOrWhiteSpace(result))
            throw new ArgumentException($"Plugin panel property '{property}' cannot be empty.");
        if (result is not null && result.Length > maxLength)
            throw new ArgumentException($"Plugin panel property '{property}' exceeds its maximum length.");
        return result;
    }

    private void Notify(PluginUiPanelSnapshot? snapshot)
    {
        var handlers = PanelChanged;
        if (handlers is null)
            return;
        foreach (Action<PluginUiPanelSnapshot?> handler in handlers.GetInvocationList())
        {
            try { handler(snapshot); }
            catch { /* UI subscribers cannot break plugin IPC handling. */ }
        }
    }
}
