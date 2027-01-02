using SilkroadBot.Application.Plugins;

namespace SilkroadBot.UnitTests;

public sealed class PluginManifestValidatorTests
{
    [Fact]
    public void TryValidate_AcceptsValidManifestAndMapsPermissions()
    {
        var manifest = new PluginManifest(
            "xbot.sample-helper",
            "Sample Helper",
            "1.2.0",
            PluginManifestValidator.SupportedApiVersion,
            "main.py",
            ["character.read", "skills.read", "ui.panel"]);

        var valid = PluginManifestValidator.TryValidate(
            manifest, out var permissions, out var error);

        Assert.True(valid, error);
        Assert.Equal(
            [PluginPermission.CharacterRead, PluginPermission.SkillsRead, PluginPermission.UiPanel],
            permissions);
    }

    [Theory]
    [InlineData("../outside.py")]
    [InlineData("..\\outside.py")]
    [InlineData("/absolute/main.py")]
    [InlineData("C:\\outside.py")]
    [InlineData("main.dll")]
    [InlineData("./main.py")]
    public void TryValidate_RejectsUnsafeEntryPoints(string entryPoint)
    {
        var manifest = ValidManifest() with { EntryPoint = entryPoint };

        Assert.False(PluginManifestValidator.TryValidate(manifest, out _, out var error));
        Assert.Contains("Entry point", error);
    }

    [Theory]
    [InlineData("Unknown.permission")]
    [InlineData("")]
    public void TryValidate_RejectsUnknownOrEmptyPermissions(string permission)
    {
        var manifest = ValidManifest() with { Permissions = [permission] };

        Assert.False(PluginManifestValidator.TryValidate(manifest, out _, out var error));
        Assert.Contains("Permissions", error);
    }

    [Fact]
    public void TryValidate_RejectsDuplicatePermissions()
    {
        var manifest = ValidManifest() with
        {
            Permissions = ["skills.read", "skills.read"]
        };

        Assert.False(PluginManifestValidator.TryValidate(manifest, out _, out _));
    }

    [Fact]
    public void TryValidate_RejectsUnsupportedApiVersion()
    {
        var manifest = ValidManifest() with { ApiVersion = "2.0" };

        Assert.False(PluginManifestValidator.TryValidate(manifest, out _, out var error));
        Assert.Contains("API version", error);
    }

    [Fact]
    public void TryValidate_RejectsInvalidPluginIdsAndVersions()
    {
        Assert.False(PluginManifestValidator.TryValidate(
            ValidManifest() with { Id = "Bad Plugin" }, out _, out _));
        Assert.False(PluginManifestValidator.TryValidate(
            ValidManifest() with { Id = "bad..plugin" }, out _, out _));
        Assert.False(PluginManifestValidator.TryValidate(
            ValidManifest() with { Id = "bad." }, out _, out _));
        Assert.False(PluginManifestValidator.TryValidate(
            ValidManifest() with { Version = "01.2.0" }, out _, out _));
    }

    private static PluginManifest ValidManifest() => new(
        "xbot.sample",
        "Sample",
        "1.0.0",
        PluginManifestValidator.SupportedApiVersion,
        "main.py",
        ["skills.read"]);
}
