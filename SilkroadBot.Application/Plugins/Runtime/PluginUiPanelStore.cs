using System.Text.Json;

namespace SilkroadBot.Application.Plugins.Runtime;

/// <summary>Stores bounded declarative panels and validated interactive control definitions.</summary>
public sealed class PluginUiPanelStore
{
    private const int MaxPanelBytes = 16 * 1024;
    private const int MaxItems = 20;
    private const int MaxActions = 10;
    private const int MaxControls = 20;
    private const int MaxOptions = 20;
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

        var title = ReadString(panel, "title", true, 80)!;
        var description = ReadString(panel, "description", false, 500);
        if (!panel.TryGetProperty("items", out var itemsElement) ||
            itemsElement.ValueKind != JsonValueKind.Array || itemsElement.GetArrayLength() > MaxItems)
            throw new ArgumentException("Plugin panel items must be an array containing at most 20 items.", nameof(panel));

        var items = new List<PluginUiPanelItem>();
        foreach (var item in itemsElement.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
                throw new ArgumentException("Each plugin panel item must be an object.", nameof(panel));
            items.Add(new PluginUiPanelItem(
                ReadString(item, "label", true, 80)!,
                ReadString(item, "value", true, 500)!));
        }

        var actions = new List<PluginUiPanelAction>();
        if (panel.TryGetProperty("actions", out var actionsElement))
        {
            if (actionsElement.ValueKind != JsonValueKind.Array || actionsElement.GetArrayLength() > MaxActions)
                throw new ArgumentException("Plugin panel actions must be an array containing at most 10 actions.", nameof(panel));
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var action in actionsElement.EnumerateArray())
            {
                if (action.ValueKind != JsonValueKind.Object)
                    throw new ArgumentException("Each plugin panel action must be an object.", nameof(panel));
                var id = ReadId(action, "id");
                var label = ReadString(action, "label", true, 80)!;
                if (!ids.Add(id))
                    throw new ArgumentException("Plugin panel action IDs must be unique.", nameof(panel));
                actions.Add(new PluginUiPanelAction(id, label));
            }
        }

        var controls = new List<PluginUiPanelControl>();
        if (panel.TryGetProperty("controls", out var controlsElement))
        {
            if (controlsElement.ValueKind != JsonValueKind.Array || controlsElement.GetArrayLength() > MaxControls)
                throw new ArgumentException("Plugin panel controls must be an array containing at most 20 controls.", nameof(panel));
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var control in controlsElement.EnumerateArray())
            {
                if (control.ValueKind != JsonValueKind.Object)
                    throw new ArgumentException("Each plugin panel control must be an object.", nameof(panel));
                var id = ReadId(control, "id");
                var label = ReadString(control, "label", true, 80)!;
                var type = ReadString(control, "type", true, 16)!;
                var value = ReadString(control, "value", true, 500)!;
                if (!ids.Add(id))
                    throw new ArgumentException("Plugin panel control IDs must be unique.", nameof(panel));
                var options = new List<string>();
                if (control.TryGetProperty("options", out var optionsElement))
                {
                    if (optionsElement.ValueKind != JsonValueKind.Array || optionsElement.GetArrayLength() > MaxOptions)
                        throw new ArgumentException("Control options must be an array containing at most 20 values.", nameof(panel));
                    foreach (var option in optionsElement.EnumerateArray())
                    {
                        if (option.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(option.GetString()) || option.GetString()!.Length > 100)
                            throw new ArgumentException("Control options must be non-empty strings of at most 100 characters.", nameof(panel));
                        options.Add(option.GetString()!);
                    }
                }
                if (options.Distinct(StringComparer.Ordinal).Count() != options.Count)
                    throw new ArgumentException("Control options must be unique.", nameof(panel));
                switch (type)
                {
                    case "text" when options.Count == 0:
                        break;
                    case "toggle" when options.Count == 0 && value is "true" or "false":
                        break;
                    case "select" when options.Count > 0 && options.Contains(value, StringComparer.Ordinal):
                        break;
                    default:
                        throw new ArgumentException("Control type/value/options are invalid. Use text, toggle, or select.", nameof(panel));
                }
                controls.Add(new PluginUiPanelControl(id, label, type, value, Array.AsReadOnly(options.ToArray())));
            }
        }

        var snapshot = new PluginUiPanelSnapshot(
            pluginId, title, description,
            Array.AsReadOnly(items.ToArray()),
            Array.AsReadOnly(actions.ToArray()),
            Array.AsReadOnly(controls.ToArray()),
            DateTimeOffset.UtcNow);
        lock (_sync)
            _panels[pluginId] = snapshot;
        Notify(snapshot);
        return snapshot;
    }

    public bool IsControlValueValid(string pluginId, string controlId, string value)
    {
        var control = Get(pluginId)?.Controls.FirstOrDefault(item => item.Id == controlId);
        if (control is null || value is null || value.Length > 500)
            return false;
        return control.Type switch
        {
            "text" => true,
            "toggle" => value is "true" or "false",
            "select" => control.Options.Contains(value, StringComparer.Ordinal),
            _ => false
        };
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

    private static string ReadId(JsonElement element, string property)
    {
        var id = ReadString(element, property, true, 64)!;
        if (!id.All(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '_' or '-'))
            throw new ArgumentException("Plugin UI IDs may contain only ASCII letters, digits, dot, underscore, and hyphen.");
        return id;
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
