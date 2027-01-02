using SilkroadBot.Application.Clients;
using SilkroadBot.Infrastructure.Connections.Adapters;
using SilkroadBot.Application.Skills;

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

    [Fact]
    public void FindSkillAdapter_DoesNotAssumeEveryClientAdapterProvidesLiveSkills()
    {
        var registry = new ClientAdapterRegistry([new SilkroadClient1611Adapter()]);

        Assert.Null(registry.FindSkillAdapter("1.611"));
        Assert.Null(registry.FindSkillAdapter("1.610"));
    }

    [Fact]
    public void FindSkillAdapter_ReturnsOnlyExplicitSkillCapability()
    {
        var adapter = new SkillCapableAdapter();
        var registry = new ClientAdapterRegistry([adapter]);

        Assert.Same(adapter, registry.FindSkillAdapter("1.611"));
    }

    private sealed class SkillCapableAdapter : IClientSkillAdapter
    {
        public string Id => "skill-capable-test";
        public string DisplayName => "Skill-capable test adapter";
        public string ClientVersion => "1.611";
        public bool SupportsClientVersion(string clientVersion) =>
            string.Equals(clientVersion?.Trim(), ClientVersion, StringComparison.OrdinalIgnoreCase);

        public event Action<CharacterSkillSnapshot>? SnapshotChanged;

        public Task<CharacterSkillSnapshot?> GetCurrentSnapshotAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult<CharacterSkillSnapshot?>(null);
    }

    private sealed class DuplicateIdAdapter : IClientAdapter
    {
        public string Id => "SILKROAD-CLIENT-1.611";
        public string DisplayName => "Duplicate";
        public string ClientVersion => "other";
        public bool SupportsClientVersion(string clientVersion) => false;
    }
}
