namespace SilkroadBot.Application.Skills;

/// <summary>
/// Immutable lookup catalog for skill reference metadata.
/// Parsing client-specific reference files belongs in a separate adapter.
/// </summary>
public sealed class SkillReferenceCatalog
{
    private readonly IReadOnlyDictionary<int, SkillReferenceMetadata> skills;

    private SkillReferenceCatalog(IReadOnlyDictionary<int, SkillReferenceMetadata> skills)
    {
        this.skills = skills;
    }

    public int Count => skills.Count;

    public IReadOnlyCollection<SkillReferenceMetadata> Skills =>
        skills.Values.OrderBy(skill => skill.SkillId).ToArray();

    public bool TryGet(int skillId, out SkillReferenceMetadata? skill) =>
        skills.TryGetValue(skillId, out skill);

    public static bool TryCreate(
        IEnumerable<SkillReferenceMetadata>? entries,
        out SkillReferenceCatalog? catalog,
        out string error)
    {
        catalog = null;
        error = string.Empty;

        if (entries is null)
        {
            error = "Skill reference entries are required.";
            return false;
        }

        var lookup = new Dictionary<int, SkillReferenceMetadata>();
        foreach (var entry in entries)
        {
            if (entry is null || entry.SkillId <= 0 || string.IsNullOrWhiteSpace(entry.Name))
            {
                error = "Every skill must have a positive ID and a non-empty name.";
                return false;
            }

            if (!lookup.TryAdd(entry.SkillId, entry with { Name = entry.Name.Trim() }))
            {
                error = $"Duplicate skill ID: {entry.SkillId}.";
                return false;
            }
        }

        catalog = new SkillReferenceCatalog(lookup);
        return true;
    }
}
