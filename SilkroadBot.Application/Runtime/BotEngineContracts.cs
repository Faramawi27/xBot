namespace SilkroadBot.Application.Runtime;

public enum BotEngineState
{
    Stopped,
    Starting,
    Ready,
    Running,
    Stopping,
    Faulted
}

public sealed record BotEngineSessionOptions(
    Guid SessionId,
    string ClientAdapterId,
    string ClientVersion,
    string ServerProfileId,
    string? CharacterName = null);

public sealed record BotEngineSnapshot(
    Guid SessionId,
    BotEngineState State,
    DateTimeOffset UpdatedAtUtc,
    string? ErrorCode = null,
    string? Message = null);

public sealed record BotEngineCommandResult(
    bool Succeeded,
    string Code,
    string Message,
    BotEngineSnapshot Snapshot);

/// <summary>
/// A runtime feature module. Implementations must be session-safe and honor cancellation.
/// This contract does not itself provide game-client commands or telemetry.
/// </summary>
public interface IBotEngineModule
{
    string Id { get; }
    bool IsRequired { get; }
    Task InitializeAsync(BotEngineSessionOptions session, CancellationToken cancellationToken);
    Task StartAsync(BotEngineSessionOptions session, CancellationToken cancellationToken);
    Task StopAsync(BotEngineSessionOptions session, CancellationToken cancellationToken);
}
