using SilkroadBot.Application.Connections;

namespace SilkroadBot.Application.Clients;

/// <summary>
/// Immutable identity and compatibility context for one verified game-client process.
/// Factories must create isolated telemetry state for every context/session.
/// </summary>
public sealed record ClientSessionTelemetryContext
{
    public ClientSessionTelemetryContext(VerifiedClientProcessSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.SessionId == Guid.Empty)
            throw new ArgumentException("A verified session must have a non-empty session ID.", nameof(session));
        if (string.IsNullOrWhiteSpace(session.ClientVersion))
            throw new ArgumentException("A verified session must include a client version.", nameof(session));

        SessionId = session.SessionId;
        Process = session.Process ?? throw new ArgumentException("A verified session must include process identity.", nameof(session));
        ServerName = session.ServerName?.Trim();
        ClientVersion = session.ClientVersion.Trim();
    }

    public Guid SessionId { get; }
    public GameClientInfo Process { get; }
    public string? ServerName { get; }
    public string ClientVersion { get; }
}
