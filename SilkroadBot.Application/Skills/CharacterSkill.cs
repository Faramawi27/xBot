namespace SilkroadBot.Application.Skills;

/// <summary>
/// A skill currently learned by a specific in-game character.
/// Reference metadata (name and icon) may be enriched separately.
/// </summary>
public sealed record CharacterSkill
{
    public CharacterSkill(int skillId, int level, string? name = null, string? uiIconFile = null)
    {
        if (skillId <= 0)
            throw new ArgumentOutOfRangeException(nameof(skillId), "Skill ID must be positive.");
        if (level < 0)
            throw new ArgumentOutOfRangeException(nameof(level), "Skill level cannot be negative.");

        SkillId = skillId;
        Level = level;
        Name = string.IsNullOrWhiteSpace(name) ? null : name.Trim();
        UiIconFile = string.IsNullOrWhiteSpace(uiIconFile) ? null : uiIconFile.Trim();
    }

    public int SkillId { get; }
    public int Level { get; }
    public string? Name { get; }
    public string? UiIconFile { get; }
    public string IconArchivePath => SkillIconPathResolver.GetPathOrDefault(UiIconFile);
}

/// <summary>
/// Immutable skill state captured from one logged-in character.
/// It contains only observed skills; it never invents reference entries.
/// </summary>
public sealed class CharacterSkillSnapshot
{
    public CharacterSkillSnapshot(
        string characterName,
        IEnumerable<CharacterSkill> skills,
        DateTimeOffset capturedAt)
    {
        if (string.IsNullOrWhiteSpace(characterName))
            throw new ArgumentException("A character name is required.", nameof(characterName));
        ArgumentNullException.ThrowIfNull(skills);

        var materialized = skills.ToArray();
        if (materialized.Any(skill => skill is null))
            throw new ArgumentException("Skill entries cannot contain null values.", nameof(skills));
        if (materialized.Select(skill => skill.SkillId).Distinct().Count() != materialized.Length)
            throw new ArgumentException("A character snapshot cannot contain duplicate skill IDs.", nameof(skills));

        CharacterName = characterName.Trim();
        Skills = Array.AsReadOnly(materialized.OrderBy(skill => skill.SkillId).ToArray());
        CapturedAt = capturedAt;
    }

    public string CharacterName { get; }
    public IReadOnlyList<CharacterSkill> Skills { get; }
    public DateTimeOffset CapturedAt { get; }
}
