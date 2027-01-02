using SilkroadBot.Domain.Navigation;

namespace SilkroadBot.UnitTests;

public sealed class NavigationGraphJsonReaderTests
{
    [Fact]
    public void Read_ImportsVersionOneGraphAndPreservesDirectedEdges()
    {
        const string json = """
        {
          "schemaVersion": 1,
          "nodes": [
            { "id": "town", "x": 10, "y": 20, "region": " Jangan " },
            { "id": "gate", "x": 30, "y": 40 }
          ],
          "edges": [
            { "from": "town", "to": "gate", "cost": 2.5, "bidirectional": false }
          ]
        }
        """;

        var graph = NavigationGraphJsonReader.Read(json);

        Assert.Equal(2, graph.Nodes.Count);
        Assert.Equal(" Jangan ", graph.GetNode("town")!.Region);
        Assert.Single(graph.GetOutgoingEdges("town"));
        Assert.Empty(graph.GetOutgoingEdges("gate"));
    }

    [Fact]
    public void Read_UsesBidirectionalDefaultWhenOmitted()
    {
        var graph = NavigationGraphJsonReader.Read("""
        {"schemaVersion":1,"nodes":[{"id":"a","x":0,"y":0},{"id":"b","x":1,"y":1}],
         "edges":[{"from":"a","to":"b","cost":1}]}
        """);

        Assert.Single(graph.GetOutgoingEdges("a"));
        Assert.Single(graph.GetOutgoingEdges("b"));
    }

    [Theory]
    [InlineData("""{"schemaVersion":2,"nodes":[{"id":"a","x":0,"y":0}],"edges":[]}""")]
    [InlineData("""{"schemaVersion":1,"nodes":[{"id":"a","x":0,"y":0}],"edges":[{"from":"a","to":"missing","cost":1}]}""")]
    [InlineData("""{"schemaVersion":1,"nodes":[{"id":"a","x":0,"y":0}],"edges":[{"from":"a","to":"a","cost":0}]}""")]
    [InlineData("""{"schemaVersion":1,"nodes":[{"id":"a","x":0,"y":0,"oops":true}],"edges":[]}""")]
    [InlineData("""{"schemaVersion":1,"schemaVersion":1,"nodes":[{"id":"a","x":0,"y":0}],"edges":[]}""")]
    [InlineData("""{"schemaVersion":1,"nodes":[],"edges":[]}""")]
    public void Read_RejectsUnsupportedOrUnsafeDocuments(string json)
    {
        Assert.Throws<FormatException>(() => NavigationGraphJsonReader.Read(json));
    }

    [Fact]
    public void Read_RejectsOversizedDocuments()
    {
        var json = new string(' ', NavigationGraphJsonReader.MaximumDocumentBytes + 1);
        Assert.Throws<FormatException>(() => NavigationGraphJsonReader.Read(json));
    }

    [Fact]
    public void Read_RejectsMalformedJson()
    {
        Assert.Throws<FormatException>(() => NavigationGraphJsonReader.Read("{"));
    }
}
