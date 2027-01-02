using SilkroadBot.Application.Skills;

namespace SilkroadBot.Application.Plugins.Events;

/// <summary>Published when an adapter reports the learned skills for a character.</summary>
public sealed record CharacterSkillsChangedEvent : PluginEvent
{
    public CharacterSkillsChangedEvent(Guid sessionId, CharacterSkillSnapshot snapshot)
        : base(PluginEventContract.CharacterSkillsChanged, sessionId,
            (snapshot ?? throw new ArgumentNullException(nameof(snapshot))).CapturedAt)
    {
        Snapshot = snapshot;
    }

    public CharacterSkillSnapshot Snapshot { get; }
}
