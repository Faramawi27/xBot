namespace SilkroadBot.Infrastructure.Data;

/// <summary>One explicitly approved plugin capability.</summary>
public sealed class PluginPermissionGrantEntity
{
    public string PluginId { get; set; } = string.Empty;
    public int Permission { get; set; }
}
