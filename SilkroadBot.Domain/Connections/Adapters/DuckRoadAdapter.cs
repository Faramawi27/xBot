
using SilkroadBot.Domain.Connections.Adapters;

namespace SilkroadBot.Infrastructure.Connections.Adapters;

public sealed class DuckRoadAdapter : IServerAdapter
{
    public string ServerName => "DuckRoad";
    public string ClientVersion => "1.611";

    public string Host => "51.254.3.210";
    public int Port => 18053;

    public string ExpectedClientSha256 =>
        "F7379122591723D3A52471F7A0B9A87C059123EC1C6DAB7D976B2CE0DA95942A";

    public bool Supports(string serverName, string clientVersion)
    {
        return string.Equals(
                   serverName,
                   ServerName,
                   StringComparison.OrdinalIgnoreCase)
               &&
               string.Equals(
                   clientVersion,
                   ClientVersion,
                   StringComparison.OrdinalIgnoreCase);
    }
}
