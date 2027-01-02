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

    [Fact]
    public void FindSessionTelemetryFactory_DoesNotAssumeEveryAdapterCanCreateSessionTelemetry()
    {
        var registry = new ClientAdapterRegistry([new SilkroadClient1611Adapter()]);

        Assert.Null(registry.FindSessionTelemetryFactory("1.611"));
        Assert.Null(registry.FindSessionTelemetryFactory("1.610"));
    }

    [Fact]
    public void FindSessionTelemetryFactory_ReturnsOnlyExplicitCapability()
    {
        var adapter = new SessionTelemetryCapableAdapter();
        var registry = new ClientAdapterRegistry([adapter]);

        Assert.Same(adapter, registry.FindSessionTelemetryFactory("1.611"));
    }

    private sealed class SessionTelemetryCapableAdapter : IClientAdapter, IClientSessionTelemetryFactory
    {
        public string Id => "session-telemetry-test";
        public string DisplayName => "Session telemetry test adapter";
        public string ClientVersion => "1.611";
        public bool SupportsClientVersion(string clientVersion) =>
            string.Equals(clientVersion?.Trim(), ClientVersion, StringComparison.OrdinalIgnoreCase);

        public IClientSessionTelemetrySession CreateSession(ClientSessionTelemetryContext context) =>
            throw new NotSupportedException("Factory behavior is not exercised by registry resolution tests.");
    }

    [Fact]
    public void FindCharacterSessionProvider_DoesNotAssumeEveryClientAdapterProvidesLoginTelemetry()
    {
        var registry = new ClientAdapterRegistry([new SilkroadClient1611Adapter()]);

        Assert.Null(registry.FindCharacterSessionProvider("1.611"));
        Assert.Null(registry.FindCharacterSessionProvider("1.610"));
    }

    [Fact]
    public void FindCharacterSessionProvider_ReturnsOnlyExplicitCapability()
    {
        var adapter = new CharacterSessionCapableAdapter();
        var registry = new ClientAdapterRegistry([adapter]);

        Assert.Same(adapter, registry.FindCharacterSessionProvider("1.611"));
    }

    private sealed class CharacterSessionCapableAdapter : IClientAdapter, ICharacterSessionProvider
    {
        public string Id => "character-session-test";
        public string DisplayName => "Character-session test adapter";
        public string ClientVersion => "1.611";
        public bool SupportsClientVersion(string clientVersion) =>
            string.Equals(clientVersion?.Trim(), ClientVersion, StringComparison.OrdinalIgnoreCase);

        public event Action<SilkroadBot.Application.Connections.CharacterSessionSnapshot>? SnapshotChanged;

        public Task<SilkroadBot.Application.Connections.CharacterSessionSnapshot?> GetCurrentSnapshotAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult<SilkroadBot.Application.Connections.CharacterSessionSnapshot?>(null);
    }

    private sealed class DuplicateIdAdapter : IClientAdapter
    {
        public string Id => "SILKROAD-CLIENT-1.611";
        public string DisplayName => "Duplicate";
        public string ClientVersion => "other";
        public bool SupportsClientVersion(string clientVersion) => false;
    }
}
