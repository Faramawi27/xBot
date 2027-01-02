using SilkroadBot.Application.Skills;

namespace SilkroadBot.Application.Clients;

/// <summary>
/// Owns the optional telemetry providers created for exactly one verified client process.
/// Dispose must stop polling/listeners and release all process-specific resources.
/// </summary>
public interface IClientSessionTelemetrySession : IDisposable
{
    ICharacterSessionProvider? CharacterSessionProvider { get; }
    ICharacterSkillProvider? CharacterSkillProvider { get; }
}
