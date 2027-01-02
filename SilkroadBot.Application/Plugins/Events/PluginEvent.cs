namespace SilkroadBot.Application.Plugins.Events;

/// <summary>
/// Versioned event base contract exposed to future plugin adapters.
/// ContractVersion is independent from the plugin manifest/API version.
/// </summary>
public abstract record PluginEvent
{
    protected PluginEvent(string eventName, Guid sessionId, DateTimeOffset occurredAt)
    {
        if (string.IsNullOrWhiteSpace(eventName))
            throw new ArgumentException("An event name is required.", nameof(eventName));
        if (sessionId == Guid.Empty)
            throw new ArgumentException("A verified client session ID is required.", nameof(sessionId));

        EventId = Guid.NewGuid();
        EventName = eventName;
        ContractVersion = PluginEventContract.CurrentVersion;
        SessionId = sessionId;
        OccurredAt = occurredAt;
    }

    public Guid EventId { get; }
    public string EventName { get; }
    public int ContractVersion { get; }
    public Guid SessionId { get; }
    public DateTimeOffset OccurredAt { get; }
}
