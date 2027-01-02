using SilkroadBot.Application.Connections;

namespace SilkroadBot.Application.Plugins.Events;

/// <summary>Published when an adapter reports a new login/selected-character snapshot.</summary>
public sealed record CharacterSessionChangedEvent : PluginEvent
{
    public CharacterSessionChangedEvent(Guid sessionId, CharacterSessionSnapshot snapshot)
        : base(PluginEventContract.CharacterSessionChanged, sessionId,
            (snapshot ?? throw new ArgumentNullException(nameof(snapshot))).CapturedAt)
    {
        Snapshot = snapshot;
    }

    public CharacterSessionSnapshot Snapshot { get; }
}
