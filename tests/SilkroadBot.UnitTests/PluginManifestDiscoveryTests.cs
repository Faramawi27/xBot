using System.Text;
using SilkroadBot.Application.Plugins;

namespace SilkroadBot.UnitTests;

public sealed class PluginManifestDiscoveryTests
{
    [Fact]
    public void Discover_FindsValidPluginButDoesNotGrantPermissionsOrExecuteIt()
    {
        using var folder = new TemporaryPluginFolder();
        var pluginFolder = folder.CreatePlugin("sample");
        pluginFolder.WriteManifest("""{"id":"sample.plugin","name":"Sample","version":"1.0.0","apiVersion":"1.0","entryPoint":"main.py","permissions":["skills.read"]}""");
        pluginFolder.WriteFile("main.py", "# Python entry point; discovery must not execute this file.");

        var result = new PluginManifestDiscovery().Discover(folder.Root);

        var plugin = Assert.Single(result.Plugins);
        Assert.Equal("sample.plugin", plugin.Manifest.Id);
        Assert.Equal([PluginPermission.SkillsRead], plugin.RequestedPermissions);
        Assert.Empty(result.Issues);
    }

    [Fact]
    public void Discover_IsolatesInvalidPluginAndContinues()
    {
        using var folder = new TemporaryPluginFolder();
        folder.CreatePlugin("broken").WriteManifest("""{"id":"Bad ID"}""");
        var valid = folder.CreatePlugin("valid");
        valid.WriteManifest("""{"id":"valid.plugin","name":"Valid","version":"1.0.0","apiVersion":"1.0","entryPoint":"main.py","permissions":[]}""");
        valid.WriteFile("main.py", "# no execution");

        var result = new PluginManifestDiscovery().Discover(folder.Root);

        Assert.Single(result.Plugins);
        Assert.Contains(result.Issues, issue => issue.DirectoryName == "broken");
    }

    [Fact]
    public void Discover_RejectsDuplicatePluginIds()
    {
        using var folder = new TemporaryPluginFolder();
        var first = folder.CreatePlugin("first");
        first.WriteManifest("""{"id":"same.plugin","name":"First","version":"1.0.0","apiVersion":"1.0","entryPoint":"main.py","permissions":[]}""");
        first.WriteFile("main.py", "# first");
        var second = folder.CreatePlugin("second");
        second.WriteManifest("""{"id":"same.plugin","name":"Second","version":"1.0.0","apiVersion":"1.0","entryPoint":"main.py","permissions":[]}""");
        second.WriteFile("main.py", "# second");

        var result = new PluginManifestDiscovery().Discover(folder.Root);

        Assert.Single(result.Plugins);
        Assert.Contains(result.Issues, issue => issue.Message.Contains("Duplicate plugin ID", StringComparison.Ordinal));
    }

    [Fact]
    public void Discover_ReportsMissingEntryPoint()
    {
        using var folder = new TemporaryPluginFolder();
        folder.CreatePlugin("sample").WriteManifest("""{"id":"sample.plugin","name":"Sample","version":"1.0.0","apiVersion":"1.0","entryPoint":"main.py","permissions":[]}""");

        var result = new PluginManifestDiscovery().Discover(folder.Root);

        Assert.Empty(result.Plugins);
        Assert.Contains(result.Issues, issue => issue.Message.Contains("entry point", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void JsonReader_RejectsOversizedAndUnknownFieldManifests()
    {
        var oversized = Encoding.UTF8.GetBytes(new string('x', PluginManifestJsonReader.MaximumManifestBytes + 1));
        Assert.False(PluginManifestJsonReader.TryRead(oversized, out _, out _, out _));

        var unknown = Encoding.UTF8.GetBytes("""{"id":"sample.plugin","name":"Sample","version":"1.0.0","apiVersion":"1.0","entryPoint":"main.py","permissions":[],"unexpected":true}""");
        Assert.False(PluginManifestJsonReader.TryRead(unknown, out _, out _, out _));
    }

    private sealed class TemporaryPluginFolder : IDisposable
    {
        public string Root { get; } = Path.Combine(Path.GetTempPath(), "xbot-plugin-tests-" + Guid.NewGuid().ToString("N"));

        public TemporaryPluginFolder() => Directory.CreateDirectory(Root);

        public TemporaryPluginFolder CreatePlugin(string name)
        {
            Directory.CreateDirectory(Path.Combine(Root, name));
            return new TemporaryPluginFolder(Path.Combine(Root, name));
        }

        private TemporaryPluginFolder(string root, bool nested = true)
        {
            Root = root;
            if (nested) Directory.CreateDirectory(root);
        }

        public void WriteManifest(string json) =>
            File.WriteAllText(Path.Combine(Root, "plugin.json"), json);

        public void WriteFile(string relativePath, string content)
        {
            var path = Path.Combine(Root, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
        }

        public void Dispose()
        {
            if (Directory.Exists(Root))
                Directory.Delete(Root, recursive: true);
        }
    }
}
