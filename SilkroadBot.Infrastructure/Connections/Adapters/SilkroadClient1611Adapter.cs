using SilkroadBot.Application.Clients;

namespace SilkroadBot.Infrastructure.Connections.Adapters;

/// <summary>
/// Identifies the Silkroad client 1.611 family. This registration does not imply
/// that packet, memory, skill, or other live telemetry readers are implemented.
/// </summary>
public sealed class SilkroadClient1611Adapter : IClientAdapter
{
    public string Id => "silkroad-client-1.611";
    public string DisplayName => "Silkroad Online Client 1.611";
    public string ClientVersion => "1.611";

    public bool SupportsClientVersion(string clientVersion) =>
        string.Equals(clientVersion?.Trim(), ClientVersion, StringComparison.OrdinalIgnoreCase);
}
