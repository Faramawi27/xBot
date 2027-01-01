using SilkroadBot.Application.Skills;

namespace SilkroadBot.UnitTests;

public sealed class SkillIconPathResolverTests
{
    [Theory]
    [InlineData("skill_warrior.ddj", "icon/skill_warrior.ddj")]
    [InlineData("icon/skill_warrior.ddj", "icon/skill_warrior.ddj")]
    [InlineData(@"ICON\\skill_warrior.DDJ", "icon/skill_warrior.DDJ")]
    [InlineData("./skill_warrior.ddj", "icon/skill_warrior.ddj")]
    public void TryNormalize_AcceptsSafeIconNames(string input, string expected)
    {
        var result = SkillIconPathResolver.TryNormalize(input, out var actual);

        Assert.True(result);
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("../outside.ddj")]
    [InlineData("icon/../../outside.ddj")]
    [InlineData("/absolute/icon.ddj")]
    [InlineData(@"C:\\icons\\icon.ddj")]
    [InlineData("icon//broken.ddj")]
    [InlineData("skill.png")]
    [InlineData("folder/./skill.ddj")]
    public void TryNormalize_RejectsInvalidOrUnsafeNames(string? input)
    {
        var result = SkillIconPathResolver.TryNormalize(input, out var actual);

        Assert.False(result);
        Assert.Equal(SkillIconPathResolver.DefaultIconFileName, actual);
    }

    [Fact]
    public void GetPathOrDefault_UsesDefaultIconForInvalidName()
    {
        Assert.Equal("icon/icon_default.ddj",
            SkillIconPathResolver.GetPathOrDefault("../escape.ddj"));
    }
}
