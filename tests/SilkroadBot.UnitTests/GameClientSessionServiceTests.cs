using System.Net;
using SilkroadBot.Application.Connections;
using SilkroadBot.Domain.Connections.Adapters;

namespace SilkroadBot.UnitTests;

public sealed class GameClientSessionServiceTests
{
    private const string Fingerprint = "ABCDEF0123456789";
    private readonly GameClientSessionService _service = new();

    [Fact]
    public void Evaluate_ReturnsNoProfileSelected_WhenProfileIsNull()
    {
        var result = _service.Evaluate(null, Array.Empty<GameClientInfo>(), CreateAdapter());

        Assert.Equal(GameClientSessionState.NoProfileSelected, result.State);
        Assert.Null(result.Client);
    }

    [Fact]
    public void Evaluate_ReturnsClientNotRunning_WhenSelectedPathIsAbsent()
    {
        var result = _service.Evaluate(CreateProfile(), Array.Empty<GameClientInfo>(), CreateAdapter());

        Assert.Equal(GameClientSessionState.ClientNotRunning, result.State);
    }

    [Fact]
    public void Evaluate_ReturnsUnsupportedProfile_WhenServerProfileCannotBeParsed()
    {
        var result = _service.Evaluate(
            CreateProfile(serverProfile: "DuckRoad"),
            new[] { CreateClient() },
            CreateAdapter());

        Assert.Equal(GameClientSessionState.UnsupportedServerProfile, result.State);
    }

    [Fact]
    public void Evaluate_ReturnsUnsupportedProfile_WhenAdapterDoesNotMatch()
    {
        var result = _service.Evaluate(
            CreateProfile(),
            new[] { CreateClient() },
            new TestAdapter("Other", "1.0", Fingerprint));

        Assert.Equal(GameClientSessionState.UnsupportedServerProfile, result.State);
    }

    [Fact]
    public void Evaluate_ReturnsFingerprintMismatch_WhenHashDiffers()
    {
        var result = _service.Evaluate(
            CreateProfile(),
            new[] { CreateClient(sha256: "WRONG") },
            CreateAdapter());

        Assert.Equal(GameClientSessionState.ClientFingerprintMismatch, result.State);
        Assert.NotNull(result.Client);
    }

    [Fact]
    public void Evaluate_ReturnsVerified_WhenProfileProcessAndAdapterMatch()
    {
        var result = _service.Evaluate(
            CreateProfile(),
            new[] { CreateClient() },
            CreateAdapter());

        Assert.Equal(GameClientSessionState.Verified, result.State);
        Assert.Equal("DuckRoad", result.ServerName);
        Assert.Equal("1.611", result.ClientVersion);
        Assert.Contains("Login state is not established", result.Message);
    }

    private static ClientInstance CreateProfile(string serverProfile = "DuckRoad 1.611") => new()
    {
        Name = "DuckRoad Test",
        ExecutablePath = Path.Combine(Path.GetTempPath(), "xBot-test", "sro_client.exe"),
        ServerProfile = serverProfile
    };

    private static GameClientInfo CreateClient(string sha256 = Fingerprint) => new()
    {
        ProcessId = 1234,
        ProcessName = "sro_client",
        ExecutablePath = Path.Combine(Path.GetTempPath(), "xBot-test", "sro_client.exe"),
        StartTime = DateTime.UtcNow,
        Sha256 = sha256
    };

    private static IServerAdapter CreateAdapter() => new TestAdapter("DuckRoad", "1.611", Fingerprint);

    private sealed class TestAdapter(string name, string version, string fingerprint) : IServerAdapter
    {
        public string ServerName => name;
        public string ClientVersion => version;
        public string Host => IPAddress.Loopback.ToString();
        public int Port => 18053;
        public string ExpectedClientSha256 => fingerprint;

        public bool Supports(string serverName, string clientVersion) =>
            string.Equals(serverName, ServerName, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(clientVersion, ClientVersion, StringComparison.OrdinalIgnoreCase);
    }
}
