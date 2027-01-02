namespace SilkroadBot.Application.Plugins;

/// <summary>Durable storage contract for explicitly approved plugin permissions.</summary>
public interface IPluginPermissionGrantPersistence
{
    IReadOnlyDictionary<string, IReadOnlyList<PluginPermission>> Load();
    void Save(IReadOnlyDictionary<string, IReadOnlyList<PluginPermission>> grants);
}
