using SilkroadBot.Application.Plugins;

namespace SilkroadBot.UnitTests;

public sealed class PluginPermissionGrantStoreTests
{
    [Fact]
    public void NewStore_HasNoImplicitGrants()
    {
        var store = new PluginPermissionGrantStore();

        Assert.False(store.IsGranted("sample.plugin", PluginPermission.SkillsRead));
        Assert.Empty(store.GetGrantedPermissions("sample.plugin"));
    }

    [Fact]
    public void Grant_AddsOnlyExplicitlyApprovedCapability()
    {
        var store = new PluginPermissionGrantStore();

        Assert.True(store.Grant("sample.plugin", PluginPermission.SkillsRead));

        Assert.True(store.IsGranted("sample.plugin", PluginPermission.SkillsRead));
        Assert.False(store.IsGranted("sample.plugin", PluginPermission.CharacterRead));
        Assert.Equal([PluginPermission.SkillsRead], store.GetGrantedPermissions("sample.plugin"));
    }

    [Fact]
    public void Grant_DoesNotDuplicateExistingGrant()
    {
        var store = new PluginPermissionGrantStore();

        Assert.True(store.Grant("sample.plugin", PluginPermission.SkillsRead));
        Assert.False(store.Grant("sample.plugin", PluginPermission.SkillsRead));
        Assert.Single(store.GetGrantedPermissions("sample.plugin"));
    }

    [Fact]
    public void Revoke_RemovesOnlySelectedCapability()
    {
        var store = new PluginPermissionGrantStore();
        store.Grant("sample.plugin", PluginPermission.SkillsRead);
        store.Grant("sample.plugin", PluginPermission.CharacterRead);

        Assert.True(store.Revoke("sample.plugin", PluginPermission.SkillsRead));

        Assert.False(store.IsGranted("sample.plugin", PluginPermission.SkillsRead));
        Assert.True(store.IsGranted("sample.plugin", PluginPermission.CharacterRead));
    }

    [Fact]
    public void ClearPlugin_RemovesAllItsGrantsWithoutAffectingOtherPlugins()
    {
        var store = new PluginPermissionGrantStore();
        store.Grant("sample.plugin", PluginPermission.SkillsRead);
        store.Grant("other.plugin", PluginPermission.PartyRead);

        Assert.True(store.ClearPlugin("sample.plugin"));

        Assert.Empty(store.GetGrantedPermissions("sample.plugin"));
        Assert.True(store.IsGranted("other.plugin", PluginPermission.PartyRead));
    }

    [Fact]
    public void InvalidPermission_IsRejected()
    {
        var store = new PluginPermissionGrantStore();

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            store.Grant("sample.plugin", (PluginPermission)999));
    }
}
