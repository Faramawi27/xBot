
namespace SilkroadBot.Domain.Connections.Adapters;

public interface IServerAdapter
{
    string ServerName { get; }
    string ClientVersion { get; }
    string Host { get; }
    int Port { get; }
    string ExpectedClientSha256 { get; }

    bool Supports(string serverName, string clientVersion);
}
