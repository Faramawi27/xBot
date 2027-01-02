using SilkroadBot.Application.Skills;

namespace SilkroadBot.UnitTests;

public sealed class SkillReferenceCatalogStoreTests
{
    [Fact]
    public void Publish_ExposesTheLatestImmutableCatalog()
    {
        var store = new SkillReferenceCatalogStore();
        Assert.Null(store.Current);

        Assert.True(SkillReferenceCatalog.TryCreate(
            [new SkillReferenceMetadata(7, "Fire Bolt", "fire.ddj")],
            out var first, out var error), error);
        store.Publish(first!);

        Assert.Same(first, store.Current);
        Assert.True(store.Current!.TryGet(7, out var skill));
        Assert.Equal("Fire Bolt", skill!.Name);
    }

    [Fact]
    public void Publish_ReplacesPreviousCatalogAtomically()
    {
        var store = new SkillReferenceCatalogStore();
        Assert.True(SkillReferenceCatalog.TryCreate(
            [new SkillReferenceMetadata(1, "First", null)],
            out var first, out var error), error);
        Assert.True(SkillReferenceCatalog.TryCreate(
            [new SkillReferenceMetadata(2, "Second", null)],
            out var second, out error), error);

        store.Publish(first!);
        store.Publish(second!);

        Assert.Same(second, store.Current);
        Assert.False(store.Current!.TryGet(1, out _));
        Assert.True(store.Current.TryGet(2, out _));
    }

    [Fact]
    public void Clear_RemovesCurrentCatalog()
    {
        var store = new SkillReferenceCatalogStore();
        Assert.True(SkillReferenceCatalog.TryCreate(
            [new SkillReferenceMetadata(1, "First", null)],
            out var catalog, out var error), error);
        store.Publish(catalog!);

        store.Clear();

        Assert.Null(store.Current);
    }

    [Fact]
    public void Publish_RejectsNullCatalog()
    {
        var store = new SkillReferenceCatalogStore();
        Assert.Throws<ArgumentNullException>(() => store.Publish(null!));
    }
}
