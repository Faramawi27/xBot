using SilkroadBot.Application.Connections;

namespace SilkroadBot.UnitTests;

public sealed class VerifiedClientProcessSessionRegistryTests
{
    [Fact]
    public void Refresh_TracksOnlyVerifiedProcesses()
    {
        var registry = new VerifiedClientProcessSessionRegistry();
        var verified = Evaluation(GameClientSessionState.Verified, Client(101));
        var unverified = Evaluation(GameClientSessionState.ClientFingerprintMismatch, Client(202));

        var result = registry.Refresh([verified, unverified]);

        var session = Assert.Single(result);
        Assert.Equal(101, session.Process.ProcessId);
        Assert.Equal("DuckRoad", session.ServerName);
        Assert.Equal("1.611", session.ClientVersion);
        Assert.NotEqual(Guid.Empty, session.SessionId);
    }

    [Fact]
    public void Refresh_PreservesSessionIdForSameProcessIdentity()
    {
        var registry = new VerifiedClientProcessSessionRegistry();
        var first = Client(101);
        var initial = Assert.Single(registry.Refresh([Evaluation(GameClientSessionState.Verified, first)]));

        var refreshed = Assert.Single(registry.Refresh([
            Evaluation(GameClientSessionState.Verified, Client(101, hash: "UPDATED"))
        ]));

        Assert.Equal(initial.SessionId, refreshed.SessionId);
        Assert.Equal("UPDATED", refreshed.Process.Sha256);
        Assert.Equal("DuckRoad", refreshed.ServerName);
        Assert.Equal("1.611", refreshed.ClientVersion);
    }

    [Fact]
    public void Refresh_RemovesExitedProcessAndCreatesNewIdentityForRestart()
    {
        var registry = new VerifiedClientProcessSessionRegistry();
        var initial = Assert.Single(registry.Refresh([
            Evaluation(GameClientSessionState.Verified, Client(101))
        ]));

        Assert.Empty(registry.Refresh([]));

        var restarted = Assert.Single(registry.Refresh([
            Evaluation(GameClientSessionState.Verified, Client(101, start: DateTime.UtcNow.AddMinutes(1)))
        ]));

        Assert.NotEqual(initial.SessionId, restarted.SessionId);
    }

    [Fact]
    public void Refresh_RaisesChangeEventWhenServerOrClientMetadataChanges()
    {
        var registry = new VerifiedClientProcessSessionRegistry();
        var changes = 0;
        registry.SessionsChanged += _ => changes++;

        registry.Refresh([Evaluation(GameClientSessionState.Verified, Client(101))]);
        registry.Refresh([new GameClientSessionResult(
            GameClientSessionState.Verified, Client(101), "verified", "OtherServer", "1.612")]);

        var session = Assert.Single(registry.GetCurrent());
        Assert.Equal("OtherServer", session.ServerName);
        Assert.Equal("1.612", session.ClientVersion);
        Assert.Equal(2, changes);
    }

    [Fact]
    public void Refresh_RaisesChangeEventOnlyWhenSessionMembershipChanges()
    {
        var registry = new VerifiedClientProcessSessionRegistry();
        var changes = 0;
        registry.SessionsChanged += _ => changes++;
        var client = Client(101);

        registry.Refresh([Evaluation(GameClientSessionState.Verified, client)]);
        registry.Refresh([Evaluation(GameClientSessionState.Verified, Client(101, hash: "UPDATED"))]);
        registry.Refresh([]);

        Assert.Equal(2, changes);
    }

    private static GameClientSessionResult Evaluation(
        GameClientSessionState state,
        GameClientInfo client) =>
        new(state, client, state.ToString(), "DuckRoad", "1.611");

    private static GameClientInfo Client(
        int processId,
        DateTime? start = null,
        string hash = "ABC123") =>
        new()
        {
            ProcessId = processId,
            ProcessName = "sro_client",
            ExecutablePath = Path.Combine(Path.GetTempPath(), "xBot", "sro_client.exe"),
            StartTime = start ?? new DateTime(2027, 1, 2, 10, 0, 0, DateTimeKind.Utc),
            Sha256 = hash
        };
}
