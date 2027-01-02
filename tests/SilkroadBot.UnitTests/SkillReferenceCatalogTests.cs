using SilkroadBot.Application.Skills;

namespace SilkroadBot.UnitTests;

public sealed class SkillReferenceCatalogTests
{
    [Fact]
    public void TryCreate_BuildsSortedCatalogAndTrimsNames()
    {
        var created = SkillReferenceCatalog.TryCreate(
            [
                new SkillReferenceMetadata(20, "  Fire Bolt  ", "fire_bolt.ddj"),
                new SkillReferenceMetadata(10, "Ice Bolt", "icon/ice_bolt.ddj")
            ],
            out var catalog,
            out var error);

        Assert.True(created, error);
        Assert.NotNull(catalog);
        Assert.Equal(2, catalog.Count);
        Assert.Equal([10, 20], catalog.Skills.Select(skill => skill.SkillId));
        Assert.True(catalog.TryGet(20, out var skill));
        Assert.Equal("Fire Bolt", skill!.Name);
        Assert.Equal("icon/fire_bolt.ddj", skill.IconArchivePath);
    }

    [Fact]
    public void TryCreate_RejectsDuplicateIds()
    {
        var created = SkillReferenceCatalog.TryCreate(
            [
                new SkillReferenceMetadata(1, "First", "first.ddj"),
                new SkillReferenceMetadata(1, "Second", "second.ddj")
            ],
            out var catalog,
            out var error);

        Assert.False(created);
        Assert.Null(catalog);
        Assert.Contains("Duplicate skill ID", error);
    }

    [Theory]
    [InlineData(0, "Skill")]
    [InlineData(-1, "Skill")]
    [InlineData(1, " ")]
    public void TryCreate_RejectsInvalidMetadata(int id, string name)
    {
        var created = SkillReferenceCatalog.TryCreate(
            [new SkillReferenceMetadata(id, name, null)],
            out var catalog,
            out var error);

        Assert.False(created);
        Assert.Null(catalog);
        Assert.NotEmpty(error);
    }

    [Fact]
    public void Metadata_UsesDefaultIconForMissingOrUnsafeIconName()
    {
        Assert.Equal("icon/icon_default.ddj",
            new SkillReferenceMetadata(1, "Skill", null).IconArchivePath);
        Assert.Equal("icon/icon_default.ddj",
            new SkillReferenceMetadata(2, "Skill", "../outside.ddj").IconArchivePath);
    }

    [Fact]
    public void TryCreate_RejectsNullEntriesCollection()
    {
        var created = SkillReferenceCatalog.TryCreate(
            null,
            out var catalog,
            out var error);

        Assert.False(created);
        Assert.Null(catalog);
        Assert.NotEmpty(error);
    }
}
