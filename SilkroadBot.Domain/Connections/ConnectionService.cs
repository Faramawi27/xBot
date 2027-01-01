
using System;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using SilkroadBot.Domain.Connections.Adapters;

namespace SilkroadBot.Application.Connections;

public sealed class ConnectionService
{
    private readonly ServerAdapterRegistry _registry;

    public ConnectionService(ServerAdapterRegistry registry)
    {
        _registry = registry;
    }

    public IServerAdapter? FindAdapter(
        string serverName,
        string clientVersion)
    {
        return _registry.Find(serverName, clientVersion);
    }

    public async Task<bool> TestTcpConnectionAsync(
        string serverName,
        string clientVersion,
        int timeoutMilliseconds = 5000,
        CancellationToken cancellationToken = default)
    {
        if (timeoutMilliseconds <= 0)
            throw new ArgumentOutOfRangeException(
                nameof(timeoutMilliseconds));

        var adapter = _registry.Find(serverName, clientVersion);

        if (adapter is null)
            return false;

        using var client = new TcpClient();

        using var timeout =
            CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken);

        timeout.CancelAfter(timeoutMilliseconds);

        try
        {
            await client.ConnectAsync(
                adapter.Host,
                adapter.Port,
                timeout.Token);

            return client.Connected;
        }
        catch (OperationCanceledException)
            when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
        catch (SocketException)
        {
            // A refused or unreachable endpoint is a failed TCP probe, not an application error.
            return false;
        }
    }
}
