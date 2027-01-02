using SilkroadBot.Application.Party;

namespace SilkroadBot.Application.Plugins.Events;

/// <summary>Published when an adapter reports a new party snapshot.</summary>
public sealed record PartyChangedEvent : PluginEvent
{
    public PartyChangedEvent(Guid sessionId, PartySnapshot snapshot)
        : base(PluginEventContract.PartyChanged, sessionId,
            (snapshot ?? throw new ArgumentNullException(nameof(snapshot))).CapturedAt)
    {
        Snapshot = snapshot;
    }

    public PartySnapshot Snapshot { get; }
}
