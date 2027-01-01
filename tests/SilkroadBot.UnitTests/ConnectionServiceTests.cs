using System.Net;
using System.Net.Sockets;
using SilkroadBot.Application.Connections;
using SilkroadBot.Domain.Connections.Adapters;

namespace SilkroadBot.UnitTests;

public sealed class ConnectionServiceTests
{
    [Fact]
    public async Task TestTcpConnectionAsync_ReturnsTrue_WhenEndpointAcceptsTcp()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var service = CreateService(port);

        var result = await service.TestTcpConnectionAsync(
            "Test Server", "1.0", 2000);

        Assert.True(result);
    }

    [Fact]
    public async Task TestTcpConnectionAsync_ReturnsFalse_WhenEndpointRefusesConnection()
    {
        int port;
        using (var listener = new TcpListener(IPAddress.Loopback, 0))
        {
            listener.Start();
            port = ((IPEndPoint)listener.LocalEndpoint).Port;
        }

        var service = CreateService(port);

        var result = await service.TestTcpConnectionAsync(
            "Test Server", "1.0", 2000);

        Assert.False(result);
    }

    [Fact]
    public async Task TestTcpConnectionAsync_ReturnsFalse_WhenAdapterIsMissing()
    {
        var service = new ConnectionService(
            new ServerAdapterRegistry(Array.Empty<IServerAdapter>()));

        var result = await service.TestTcpConnectionAsync(
            "Unknown", "1.0");

        Assert.False(result);
    }

    [Fact]
    public async Task TestTcpConnectionAsync_RejectsNonPositiveTimeout()
    {
        var service = CreateService(12345);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            service.TestTcpConnectionAsync("Test Server", "1.0", 0));
    }

    private static ConnectionService CreateService(int port)
    {
        IServerAdapter adapter = new TestServerAdapter(port);
        return new ConnectionService(
            new ServerAdapterRegistry(new[] { adapter }));
    }

    private sealed class TestServerAdapter(int port) : IServerAdapter
    {
        public string ServerName => "Test Server";
        public string ClientVersion => "1.0";
        public string Host => IPAddress.Loopback.ToString();
        public int Port => port;
        public string ExpectedClientSha256 => new string('A', 64);

        public bool Supports(string serverName, string clientVersion) =>
            string.Equals(serverName, ServerName, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(clientVersion, ClientVersion, StringComparison.OrdinalIgnoreCase);
    }
}
