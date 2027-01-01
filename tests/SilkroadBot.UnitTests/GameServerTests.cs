
using SilkroadBot.Domain.Entities;

namespace SilkroadBot.UnitTests;

public class GameServerTests
{
    [Fact]
    public void Constructor_ShouldCreateServer_WhenDataIsValid()
    {
        var server = new GameServer(
            "Test Server",
            "vSRO 1.188",
            "Private");

        Assert.NotEqual(Guid.Empty, server.Id);
        Assert.Equal("Test Server", server.Name);
        Assert.Equal("vSRO 1.188", server.Version);
        Assert.Equal("Private", server.Locale);
        Assert.True(server.IsEnabled);
    }

    [Fact]
    public void Constructor_ShouldRejectEmptyName()
    {
        Assert.Throws<ArgumentException>(() =>
            new GameServer("", "vSRO 1.188", "Private"));
    }

    [Fact]
    public void Constructor_ShouldRejectEmptyVersion()
    {
        Assert.Throws<ArgumentException>(() =>
            new GameServer("Test Server", "", "Private"));
    }

    [Fact]
    public void Rename_ShouldUpdateServerName()
    {
        var server = new GameServer(
            "Old Server",
            "vSRO 1.188",
            "Private");

        server.Rename("New Server");

        Assert.Equal("New Server", server.Name);
    }

    [Fact]
    public void Disable_ShouldDisableServer()
    {
        var server = new GameServer(
            "Test Server",
            "vSRO 1.188",
            "Private");

        server.Disable();

        Assert.False(server.IsEnabled);
    }

    [Fact]
    public void Enable_ShouldEnableServer()
    {
        var server = new GameServer(
            "Test Server",
            "vSRO 1.188",
            "Private");

        server.Disable();
        server.Enable();

        Assert.True(server.IsEnabled);
    }
}
