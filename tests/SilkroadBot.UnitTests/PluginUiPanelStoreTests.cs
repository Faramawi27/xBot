using System.Text.Json;
using SilkroadBot.Application.Plugins.Runtime;

namespace SilkroadBot.UnitTests;

public sealed class PluginUiPanelStoreTests
{
    [Fact]
    public void Publish_StoresBoundedReadOnlyPanel()
    {
        var store = new PluginUiPanelStore();
        using var document = JsonDocument.Parse(
            """{"title":"Status","description":"Ready","items":[{"label":"Mode","value":"Monitoring"}]}""");

        var panel = store.Publish("sample.plugin", document.RootElement);

        Assert.Equal("Status", panel.Title);
        Assert.Equal("Ready", panel.Description);
        Assert.Equal("Monitoring", Assert.Single(panel.Items).Value);
        Assert.Same(panel, store.Get("sample.plugin"));
    }

    [Fact]
    public void Publish_RejectsMoreThanTwentyItems()
    {
        var store = new PluginUiPanelStore();
        var items = string.Join(",", Enumerable.Range(0, 21).Select(i =>
            $$"""{"label":"Item {{i}}","value":"Value"}"""));
        using var document = JsonDocument.Parse($$"""{"title":"Too many","items":[{{items}}]}""");

        Assert.Throws<ArgumentException>(() => store.Publish("sample.plugin", document.RootElement));
    }

    [Fact]
    public void Clear_RemovesOnlyRequestedPluginPanel()
    {
        var store = new PluginUiPanelStore();
        using var first = JsonDocument.Parse("""{"title":"First","items":[]}""");
        using var second = JsonDocument.Parse("""{"title":"Second","items":[]}""");
        store.Publish("first.plugin", first.RootElement);
        store.Publish("second.plugin", second.RootElement);

        Assert.True(store.Clear("first.plugin"));

        Assert.Null(store.Get("first.plugin"));
        Assert.Equal("Second", store.Get("second.plugin")?.Title);
    }
}
