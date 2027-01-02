namespace SilkroadBot.Application.Clients;

/// <summary>
/// Describes a client-version adapter independently from a server endpoint profile.
/// Implementations must not claim telemetry support until the relevant client format
/// has been verified and implemented.
/// </summary>
public interface IClientAdapter
{
    string Id { get; }
    string DisplayName { get; }
    string ClientVersion { get; }

    bool SupportsClientVersion(string clientVersion);
}
