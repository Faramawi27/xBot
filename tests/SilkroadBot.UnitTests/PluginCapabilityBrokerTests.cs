using System.Text.Json;
using SilkroadBot.Application.Connections;
using SilkroadBot.Application.Plugins;
using SilkroadBot.Application.Plugins.Runtime;
using SilkroadBot.Application.Skills;
using SilkroadBot.Application.Inventory;
using SilkroadBot.Application.Party;
using SilkroadBot.Application.Pets;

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

    [Fact]
    public void Handle_InventoryPartyAndPetCapabilitiesRequireIndependentGrantsAndReturnSessionSnapshots()
    {
        var grants = new PluginPermissionGrantStore();
        var inventory = new InventoryStateStore();
        var party = new PartyStateStore();
        var pets = new PetStateStore();
        var sessionId = Guid.NewGuid();
        inventory.Publish(sessionId, new InventorySnapshot("Tester", 20,
            [new InventoryItem(13, 9001, "Potion", quantity: 5)], DateTimeOffset.UtcNow));
        party.Publish(sessionId, new PartySnapshot("Tester",
            [new PartyMember("Tester", 80, 1, true), new PartyMember("Friend", 79, 2)], DateTimeOffset.UtcNow));
        pets.Publish(sessionId, new PetSnapshot("Tester",
            [new PetState(7, "Pickup pet", PetKind.Pickup, true)], DateTimeOffset.UtcNow));
        var broker = CreateBroker(grants, new CharacterSessionStateStore(), null, inventory, party, pets);

        Assert.Equal("PERMISSION_DENIED", broker.Handle("sample.plugin", CreateRequest("inventory.get_current", sessionId)).Payload.GetProperty("error").GetProperty("code").GetString());
        Assert.Equal("PERMISSION_DENIED", broker.Handle("sample.plugin", CreateRequest("party.get_current", sessionId)).Payload.GetProperty("error").GetProperty("code").GetString());
        Assert.Equal("PERMISSION_DENIED", broker.Handle("sample.plugin", CreateRequest("pets.get_current", sessionId)).Payload.GetProperty("error").GetProperty("code").GetString());

        grants.Grant("sample.plugin", PluginPermission.InventoryRead);
        grants.Grant("sample.plugin", PluginPermission.PartyRead);
        grants.Grant("sample.plugin", PluginPermission.PetsRead);
        var inventoryResponse = broker.Handle("sample.plugin", CreateRequest("inventory.get_current", sessionId));
        Assert.Equal(5, inventoryResponse.Payload.GetProperty("result").GetProperty("items")[0].GetProperty("quantity").GetInt32());
        Assert.Equal(19, inventoryResponse.Payload.GetProperty("result").GetProperty("emptySlots").GetInt32());
        var partyResponse = broker.Handle("sample.plugin", CreateRequest("party.get_current", sessionId));
        Assert.Equal(2, partyResponse.Payload.GetProperty("result").GetProperty("members").GetArrayLength());
        var petResponse = broker.Handle("sample.plugin", CreateRequest("pets.get_current", sessionId));
        Assert.Equal("Pickup", petResponse.Payload.GetProperty("result").GetProperty("pets")[0].GetProperty("kind").GetString());
    }

    private static PluginCapabilityBroker CreateBroker(
        PluginPermissionGrantStore grants,
        CharacterSessionStateStore characters,
        PluginUiPanelStore? panels = null,
        InventoryStateStore? inventory = null,
        PartyStateStore? party = null,
        PetStateStore? pets = null)
    {
        var skillStore = new CharacterSkillStateStore();
        var catalogStore = new SkillReferenceCatalogStore();
        var presentation = new CharacterSkillPresentationService(
            skillStore, catalogStore, new CharacterSkillSnapshotEnricher());
        return new PluginCapabilityBroker(grants, characters, presentation, panels, inventory, party, pets);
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
