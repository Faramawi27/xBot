using SilkroadBot.Application.Skills;

namespace SilkroadBot.UnitTests;

public sealed class SkillReferenceTextReaderTests
{
    private static readonly SkillReferenceTextLayout Layout = new(0, 1, 2);

    [Fact]
    public void TryRead_ParsesTabSeparatedRowsUsingExplicitMapping()
    {
        using var reader = new StringReader(
            "101\tFire Bolt\tfire_bolt.ddj\textra\n" +
            "102\tIce Bolt\ticon/ice_bolt.ddj\textra");

        var result = SkillReferenceTextReader.TryRead(
            reader, Layout, out var catalog, out var error);

        Assert.True(result, error);
        Assert.NotNull(catalog);
        Assert.Equal(2, catalog.Count);
        Assert.True(catalog.TryGet(101, out var skill));
        Assert.Equal("Fire Bolt", skill!.Name);
        Assert.Equal("icon/fire_bolt.ddj", skill.IconArchivePath);
    }

    [Fact]
    public void TryRead_SupportsHeaderAndUtf8Bom()
    {
        using var reader = new StringReader(
            "\uFEFFID\tName\tUI_IconFile\n" +
            "7\tLightning\tlightning.ddj");

        var result = SkillReferenceTextReader.TryRead(
            reader, Layout with { HasHeader = true }, out var catalog, out var error);

        Assert.True(result, error);
        Assert.NotNull(catalog);
        Assert.Equal(1, catalog.Count);
    }

    [Fact]
    public void TryRead_UsesDefaultIconWhenIconColumnIsEmpty()
    {
        using var reader = new StringReader("5\tBasic Attack\t");

        var result = SkillReferenceTextReader.TryRead(
            reader, Layout, out var catalog, out var error);

        Assert.True(result, error);
        Assert.True(catalog!.TryGet(5, out var skill));
        Assert.Equal("icon/icon_default.ddj", skill!.IconArchivePath);
    }

    [Theory]
    [InlineData("abc\tSkill\ticon.ddj", "invalid skill ID")]
    [InlineData("1\tSkill", "columns")]
    public void TryRead_ReportsMalformedRows(string input, string expectedError)
    {
        using var reader = new StringReader(input);

        var result = SkillReferenceTextReader.TryRead(
            reader, Layout, out var catalog, out var error);

        Assert.False(result);
        Assert.Null(catalog);
        Assert.Contains(expectedError, error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TryRead_RejectsEmptyInputAndInvalidLayout()
    {
        using var reader = new StringReader("");
        Assert.False(SkillReferenceTextReader.TryRead(
            reader, Layout, out var catalog, out _));
        Assert.Null(catalog);

        using var secondReader = new StringReader("1\tSkill\ticon.ddj");
        Assert.False(SkillReferenceTextReader.TryRead(
            secondReader, new SkillReferenceTextLayout(-1, 1, 2),
            out catalog, out _));
        Assert.Null(catalog);

        using var duplicateColumnReader = new StringReader("1\tSkill\ticon.ddj");
        Assert.False(SkillReferenceTextReader.TryRead(
            duplicateColumnReader, new SkillReferenceTextLayout(0, 0, 2),
            out catalog, out _));
        Assert.Null(catalog);
    }

    [Fact]
    public void TryRead_RejectsDuplicateSkillIds()
    {
        using var reader = new StringReader(
            "1\tFirst\tfirst.ddj\n1\tSecond\tsecond.ddj");

        var result = SkillReferenceTextReader.TryRead(
            reader, Layout, out var catalog, out var error);

        Assert.False(result);
        Assert.Null(catalog);
        Assert.Contains("Duplicate skill ID", error);
    }
}
