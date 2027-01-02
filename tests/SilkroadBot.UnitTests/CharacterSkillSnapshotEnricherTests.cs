using SilkroadBot.Application.Skills;

namespace SilkroadBot.UnitTests;

public sealed class CharacterSkillSnapshotEnricherTests
{
    [Fact]
    public void Enrich_AddsReferenceNameAndIconToObservedSkills()
    {
        var observed = new CharacterSkillSnapshot(
            "TestChar",
            [new CharacterSkill(7, 3)],
            DateTimeOffset.UnixEpoch);
        Assert.True(SkillReferenceCatalog.TryCreate(
            [new SkillReferenceMetadata(7, "Fire Bolt", "fire_bolt.ddj")],
            out var catalog,
            out var error), error);

        var result = new CharacterSkillSnapshotEnricher().Enrich(observed, catalog);

        var skill = Assert.Single(result.Skills);
        Assert.Equal(7, skill.SkillId);
        Assert.Equal(3, skill.Level);
        Assert.Equal("Fire Bolt", skill.Name);
        Assert.Equal("icon/fire_bolt.ddj", skill.IconArchivePath);
        Assert.Equal(observed.CharacterName, result.CharacterName);
        Assert.Equal(observed.CapturedAt, result.CapturedAt);
    }

    [Fact]
    public void Enrich_PreservesObservedNameAndIconOverReferenceMetadata()
    {
        var observed = new CharacterSkillSnapshot(
            "TestChar",
            [new CharacterSkill(7, 4, "Observed Name", "observed.ddj")],
            DateTimeOffset.UnixEpoch);
        Assert.True(SkillReferenceCatalog.TryCreate(
            [new SkillReferenceMetadata(7, "Reference Name", "reference.ddj")],
            out var catalog,
            out var error), error);

        var result = new CharacterSkillSnapshotEnricher().Enrich(observed, catalog);

        var skill = Assert.Single(result.Skills);
        Assert.Equal("Observed Name", skill.Name);
        Assert.Equal("icon/observed.ddj", skill.IconArchivePath);
        Assert.Equal(4, skill.Level);
    }

    [Fact]
    public void Enrich_DoesNotAddCatalogOnlySkillsToObservedSnapshot()
    {
        var observed = new CharacterSkillSnapshot(
            "TestChar",
            [new CharacterSkill(7, 1)],
            DateTimeOffset.UnixEpoch);
        Assert.True(SkillReferenceCatalog.TryCreate(
            [
                new SkillReferenceMetadata(7, "Known", "known.ddj"),
                new SkillReferenceMetadata(99, "Not Learned", "not_learned.ddj")
            ],
            out var catalog,
            out var error), error);

        var result = new CharacterSkillSnapshotEnricher().Enrich(observed, catalog);

        var skill = Assert.Single(result.Skills);
        Assert.Equal(7, skill.SkillId);
        Assert.DoesNotContain(result.Skills, item => item.SkillId == 99);
    }

    [Fact]
    public void Enrich_LeavesUnknownObservedSkillPresentWithoutInventingMetadata()
    {
        var observed = new CharacterSkillSnapshot(
            "TestChar",
            [new CharacterSkill(12345, 2)],
            DateTimeOffset.UnixEpoch);
        Assert.True(SkillReferenceCatalog.TryCreate(
            [new SkillReferenceMetadata(7, "Known", "known.ddj")],
            out var catalog,
            out var error), error);

        var result = new CharacterSkillSnapshotEnricher().Enrich(observed, catalog);

        var skill = Assert.Single(result.Skills);
        Assert.Equal(12345, skill.SkillId);
        Assert.Null(skill.Name);
        Assert.Equal("icon/icon_default.ddj", skill.IconArchivePath);
    }

    [Fact]
    public void Enrich_WithNoCatalogReturnsOriginalSnapshot()
    {
        var observed = new CharacterSkillSnapshot(
            "TestChar",
            [new CharacterSkill(7, 1)],
            DateTimeOffset.UnixEpoch);

        Assert.Same(observed, new CharacterSkillSnapshotEnricher().Enrich(observed, null));
    }
}
