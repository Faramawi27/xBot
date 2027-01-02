using System.Text.Json;
using SilkroadBot.Application.Connections;
using SilkroadBot.Application.Plugins;
using SilkroadBot.Application.Plugins.Runtime;
using SilkroadBot.Application.Skills;

namespace SilkroadBot.UnitTests;

public sealed class PluginCapabilityBrokerTests
{
    [Fact]
    public void Handle_CharacterCapabilityReturnsSessionScopedDataWhenGranted()
    {
        var grants = new PluginPermissionGrantStore();
        grants.Grant("sample.plugin", PluginPermission.CharacterRead);
        var characters = new CharacterSessionStateStore();
        var sessionId = Guid.NewGuid();
        characters.Publish(sessionId, new CharacterSessionSnapshot(
            ClientLoginState.LoggedIn, "TestCharacter", "TestServer", DateTimeOffset.UtcNow));
        var broker = CreateBroker(grants, characters);
        var request = CreateRequest("character.get_current", sessionId);

        var response = broker.Handle("sample.plugin", request);

        Assert.Equal(PluginIpcMessageType.Response, response.MessageType);
        Assert.Equal(request.MessageId, response.MessageId);
        Assert.Equal("TestCharacter", response.Payload.GetProperty("result").GetProperty("characterName").GetString());
    }

    [Fact]
    public void Handle_CharacterCapabilityIsDeniedWithoutGrant()
    {
        var broker = CreateBroker(new PluginPermissionGrantStore(), new CharacterSessionStateStore());
        var request = CreateRequest("character.get_current", Guid.NewGuid());

        var response = broker.Handle("sample.plugin", request);

        Assert.Equal(PluginIpcMessageType.Error, response.MessageType);
        Assert.Equal("PERMISSION_DENIED", response.Payload.GetProperty("error").GetProperty("code").GetString());
    }

    [Fact]
    public void Handle_SkillsCapabilityRequiresIndependentSkillsGrant()
    {
        var grants = new PluginPermissionGrantStore();
        grants.Grant("sample.plugin", PluginPermission.CharacterRead);
        var broker = CreateBroker(grants, new CharacterSessionStateStore());
        var request = CreateRequest("skills.get_current", Guid.NewGuid());

        var response = broker.Handle("sample.plugin", request);

        Assert.Equal(PluginIpcMessageType.Error, response.MessageType);
        Assert.Equal("PERMISSION_DENIED", response.Payload.GetProperty("error").GetProperty("code").GetString());
    }

    [Fact]
    public void Handle_RejectsInvalidSessionId()
    {
        var broker = CreateBroker(new PluginPermissionGrantStore(), new CharacterSessionStateStore());
        using var payload = JsonDocument.Parse("""{"capability":"character.get_current","sessionId":"invalid"}""");
        var request = new PluginIpcEnvelope(
            PluginIpcEnvelopeCodec.CurrentProtocolVersion,
            PluginIpcMessageType.Request,
            Guid.NewGuid(),
            "sample.plugin",
            payload.RootElement.Clone());

        var response = broker.Handle("sample.plugin", request);

        Assert.Equal("INVALID_ARGUMENTS", response.Payload.GetProperty("error").GetProperty("code").GetString());
    }


    [Fact]
    public void Handle_UiPublishRequiresGrantAndStoresReadOnlyPanel()
    {
        var grants = new PluginPermissionGrantStore();
        var panels = new PluginUiPanelStore();
        var broker = CreateBroker(grants, new CharacterSessionStateStore(), panels);
        var request = CreatePanelRequest();

        var denied = broker.Handle("sample.plugin", request);
        Assert.Equal("PERMISSION_DENIED", denied.Payload.GetProperty("error").GetProperty("code").GetString());

        grants.Grant("sample.plugin", PluginPermission.UiPanel);
        var response = broker.Handle("sample.plugin", request);
        Assert.Equal(PluginIpcMessageType.Response, response.MessageType);
        var panel = Assert.IsType<PluginUiPanelSnapshot>(panels.Get("sample.plugin"));
        Assert.Equal("Plugin status", panel.Title);
        Assert.Equal("Monitoring", Assert.Single(panel.Items).Value);
        Assert.Equal("refresh", Assert.Single(panel.Actions).Id);
    }

    [Fact]
    public void Handle_UiPublishRejectsInvalidPanelDefinition()
    {
        var grants = new PluginPermissionGrantStore();
        grants.Grant("sample.plugin", PluginPermission.UiPanel);
        var broker = CreateBroker(grants, new CharacterSessionStateStore(), new PluginUiPanelStore());
        using var payload = JsonDocument.Parse("""{"capability":"ui.publish","panel":{"title":"","items":[]}}""");
        var request = new PluginIpcEnvelope(
            PluginIpcEnvelopeCodec.CurrentProtocolVersion,
            PluginIpcMessageType.Request,
            Guid.NewGuid(),
            "sample.plugin",
            payload.RootElement.Clone());

        var response = broker.Handle("sample.plugin", request);

        Assert.Equal("INVALID_REQUEST", response.Payload.GetProperty("error").GetProperty("code").GetString());
    }

    private static PluginCapabilityBroker CreateBroker(
        PluginPermissionGrantStore grants,
        CharacterSessionStateStore characters,
        PluginUiPanelStore? panels = null)
    {
        var skillStore = new CharacterSkillStateStore();
        var catalogStore = new SkillReferenceCatalogStore();
        var presentation = new CharacterSkillPresentationService(
            skillStore, catalogStore, new CharacterSkillSnapshotEnricher());
        return new PluginCapabilityBroker(grants, characters, presentation, panels);
    }


    private static PluginIpcEnvelope CreatePanelRequest()
    {
        using var payload = JsonDocument.Parse("""{"capability":"ui.publish","panel":{"title":"Plugin status","description":"Worker ready","items":[{"label":"Mode","value":"Monitoring"}],"actions":[{"id":"refresh","label":"Refresh"}]}}""");
        return new PluginIpcEnvelope(
            PluginIpcEnvelopeCodec.CurrentProtocolVersion,
            PluginIpcMessageType.Request,
            Guid.NewGuid(),
            "sample.plugin",
            payload.RootElement.Clone());
    }

    private static PluginIpcEnvelope CreateRequest(string capability, Guid sessionId)
    {
        using var payload = JsonDocument.Parse(JsonSerializer.Serialize(new
        {
            capability,
            sessionId
        }));
        return new PluginIpcEnvelope(
            PluginIpcEnvelopeCodec.CurrentProtocolVersion,
            PluginIpcMessageType.Request,
            Guid.NewGuid(),
            "sample.plugin",
            payload.RootElement.Clone());
    }
}
