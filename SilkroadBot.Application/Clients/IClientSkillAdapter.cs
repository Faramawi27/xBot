using SilkroadBot.Application.Skills;

namespace SilkroadBot.Application.Clients;

/// <summary>
/// Optional capability contract for client adapters that can publish verified
/// learned-skill snapshots. A plain IClientAdapter does not imply skill telemetry.
/// </summary>
public interface IClientSkillAdapter : IClientAdapter, ICharacterSkillProvider
{
}
