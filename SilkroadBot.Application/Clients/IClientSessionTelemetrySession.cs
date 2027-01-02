using SilkroadBot.Application.Skills;
using SilkroadBot.Application.Inventory;
using SilkroadBot.Application.Party;
using SilkroadBot.Application.Pets;
using SilkroadBot.Application.Training;
using SilkroadBot.Application.Combat;
using SilkroadBot.Application.Navigation;

namespace SilkroadBot.Application.Clients;

/// <summary>
/// Owns the optional telemetry providers created for exactly one verified client process.
/// Dispose must stop polling/listeners and release all process-specific resources.
/// </summary>
public interface IClientSessionTelemetrySession : IDisposable
{
    ICharacterSessionProvider? CharacterSessionProvider { get; }
    ICharacterSkillProvider? CharacterSkillProvider { get; }
    ICharacterInventoryProvider? InventoryProvider => null;
    ICharacterPartyProvider? PartyProvider => null;
    ICharacterPetProvider? PetProvider => null;
    ICharacterTrainingTelemetryProvider? TrainingTelemetryProvider => null;
    IMonsterTelemetryProvider? MonsterTelemetryProvider => null;
    ICharacterWorldPositionProvider? WorldPositionProvider => null;
}
