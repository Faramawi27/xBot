using System.Text;
using SilkroadBot.Domain.Navigation;
using SilkroadBot.Infrastructure.Navigation;

namespace SilkroadBot.UnitTests;

public sealed class NavigationGraphFileReaderTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "xbot-navigation", Guid.NewGuid().ToString("N"));
    private readonly NavigationGraphFileReader reader = new();

    [Fact]
    public void Read_ImportsUserSelectedJsonFile()
    {
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "map.json");
        File.WriteAllText(path, """
            {"schemaVersion":1,"nodes":[{"id":"A","x":1,"y":2}],"edges":[]}
            """, Encoding.UTF8);

        var graph = reader.Read(path);

        Assert.Single(graph.Nodes);
        Assert.Equal("A", Assert.Single(graph.Nodes).Id);
    }

    [Fact]
    public void Read_DoesNotModifySourceFile()
    {
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "map.json");
        const string json = """{"schemaVersion":1,"nodes":[{"id":"A","x":1,"y":2}],"edges":[]}""";
        File.WriteAllText(path, json, Encoding.UTF8);

        _ = reader.Read(path);

        Assert.Equal(json, File.ReadAllText(path, Encoding.UTF8));
    }

    [Fact]
    public void Read_RejectsMissingFile()
    {
        Directory.CreateDirectory(directory);
        Assert.Throws<FileNotFoundException>(() => reader.Read(Path.Combine(directory, "missing.json")));
    }

    [Fact]
    public void Read_RejectsOversizedFileBeforeParsing()
    {
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "large.json");
        using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
            stream.SetLength(NavigationGraphJsonReader.MaximumDocumentBytes + 1L);

        Assert.Throws<FormatException>(() => reader.Read(path));
    }

    public void Dispose()
    {
        if (Directory.Exists(directory)) Directory.Delete(directory, true);
    }
}
