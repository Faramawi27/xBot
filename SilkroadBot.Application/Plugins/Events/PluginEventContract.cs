namespace SilkroadBot.Application.Plugins.Events;

/// <summary>Stable names and version for the host-to-plugin event contract.</summary>
public static class PluginEventContract
{
    public const int CurrentVersion = 1;

    public const string CharacterSessionChanged = "character.session.changed";
    public const string CharacterSkillsChanged = "character.skills.changed";
    public const string InventoryChanged = "character.inventory.changed";
    public const string PartyChanged = "character.party.changed";
    public const string PetsChanged = "character.pets.changed";

    public static bool IsSupportedVersion(int version) => version == CurrentVersion;
}
