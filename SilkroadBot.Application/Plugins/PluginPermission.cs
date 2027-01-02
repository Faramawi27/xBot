namespace SilkroadBot.Application.Plugins;

/// <summary>Capabilities that a plugin may request. Every grant still requires user approval.</summary>
public enum PluginPermission
{
    CharacterRead,
    SkillsRead,
    InventoryRead,
    PartyRead,
    PetsRead,
    UiPanel,
    PluginStorage
}
