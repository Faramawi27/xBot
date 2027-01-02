namespace SilkroadBot.Application.Clients;

/// <summary>
/// Optional adapter capability that creates an isolated telemetry scope for each verified
/// client process. Implementations must not share mutable process/session state between calls.
/// </summary>
public interface IClientSessionTelemetryFactory
{
    IClientSessionTelemetrySession CreateSession(ClientSessionTelemetryContext context);
}
