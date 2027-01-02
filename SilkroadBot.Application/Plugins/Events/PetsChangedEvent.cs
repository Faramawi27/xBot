using SilkroadBot.Application.Pets;

namespace SilkroadBot.Application.Plugins.Events;

/// <summary>Published when an adapter reports a new pet snapshot.</summary>
public sealed record PetsChangedEvent : PluginEvent
{
    public PetsChangedEvent(Guid sessionId, PetSnapshot snapshot)
        : base(PluginEventContract.PetsChanged, sessionId,
            (snapshot ?? throw new ArgumentNullException(nameof(snapshot))).CapturedAt)
    {
        Snapshot = snapshot;
    }

    public PetSnapshot Snapshot { get; }
}
