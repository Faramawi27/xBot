using SilkroadBot.Application.Clients;
using SilkroadBot.Infrastructure.Connections.Adapters;

namespace SilkroadBot.UnitTests;

public sealed class ClientAdapterRegistryTests
{
    [Fact]
    public void Find_ResolvesClientVersionWithoutServerNameOrEndpoint()
    {
        var adapter = new SilkroadClient1611Adapter();
        var registry = new ClientAdapterRegistry([adapter]);

        Assert.Same(adapter, registry.Find("1.611"));
        Assert.Same(adapter, registry.Find(" 1.611 "));
        Assert.Null(registry.Find("1.610"));
        Assert.Null(registry.Find(""));
    }

    [Fact]
    public void Constructor_RejectsDuplicateIds()
    {
        var first = new SilkroadClient1611Adapter();
        var second = new DuplicateIdAdapter();

        Assert.Throws<ArgumentException>(() =>
            new ClientAdapterRegistry([first, second]));
    }

    private sealed class DuplicateIdAdapter : IClientAdapter
    {
        public string Id => "SILKROAD-CLIENT-1.611";
        public string DisplayName => "Duplicate";
        public string ClientVersion => "other";
        public bool SupportsClientVersion(string clientVersion) => false;
    }
}
