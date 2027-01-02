namespace SilkroadBot.Application.Clients;

public enum ClientTelemetryState
{
    Unsupported,
    Starting,
    Active,
    Failed,
    Stopped
}

/// <summary>Observable lifecycle state for one verified client process telemetry scope.</summary>
public sealed record ClientSessionTelemetryStatus(
    Guid SessionId,
    ClientTelemetryState State,
    string Message,
    DateTimeOffset UpdatedAt,
    string? ErrorCode = null);
