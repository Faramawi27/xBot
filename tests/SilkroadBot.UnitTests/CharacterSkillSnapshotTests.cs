using SilkroadBot.Application.Skills;

namespace SilkroadBot.UnitTests;

public sealed class CharacterSkillSnapshotTests
{
    [Fact]
    public void Constructor_SortsSkillsAndNormalizesCharacterAndMetadata()
    {
        var snapshot = new CharacterSkillSnapshot(
            "  TestChar  ",
            [
                new CharacterSkill(20, 3, "  Fire Bolt ", "fire.ddj"),
                new CharacterSkill(10, 1, "Ice Bolt")
            ],
            DateTimeOffset.UnixEpoch);

        Assert.Equal("TestChar", snapshot.CharacterName);
        Assert.Equal([10, 20], snapshot.Skills.Select(skill => skill.SkillId));
        Assert.Equal("Fire Bolt", snapshot.Skills[1].Name);
        Assert.Equal("icon/fire.ddj", snapshot.Skills[1].IconArchivePath);
        Assert.Equal("icon/icon_default.ddj", snapshot.Skills[0].IconArchivePath);
    }

    [Fact]
    public void Constructor_RejectsDuplicateSkillIds()
    {
        var error = Assert.Throws<ArgumentException>(() =>
            new CharacterSkillSnapshot("TestChar",
                [new CharacterSkill(1, 1), new CharacterSkill(1, 2)],
                DateTimeOffset.UnixEpoch));

        Assert.Contains("duplicate", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-1, 1)]
    [InlineData(1, -1)]
    public void CharacterSkill_RejectsInvalidIdOrLevel(int id, int level)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CharacterSkill(id, level));
    }

    [Fact]
    public void Snapshot_RejectsBlankCharacterName()
    {
        Assert.Throws<ArgumentException>(() =>
            new CharacterSkillSnapshot(" ", [], DateTimeOffset.UnixEpoch));
    }
}
