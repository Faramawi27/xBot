using SilkroadBot.Domain.Connections.Adapters;

namespace SilkroadBot.Application.Connections;

public sealed class ServerAdapterRegistry
{
    private readonly IReadOnlyList<IServerAdapter> _adapters;

    public ServerAdapterRegistry(
        IEnumerable<IServerAdapter> adapters)
    {
        _adapters = adapters.ToList();
    }

    public IReadOnlyList<IServerAdapter> GetAll()
    {
        return _adapters;
    }

    public IServerAdapter? Find(
        string serverName,
        string clientVersion)
    {
        return _adapters.FirstOrDefault(
            adapter => adapter.Supports(
                serverName,
                clientVersion));
    }

    public bool IsSupported(
        string serverName,
        string clientVersion)
    {
        return Find(serverName, clientVersion) is not null;
    }
}