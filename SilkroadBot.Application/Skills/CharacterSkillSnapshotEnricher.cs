namespace SilkroadBot.Application.Skills;

/// <summary>
/// Enriches observed learned skills with optional reference names and icon paths.
/// The observed snapshot remains authoritative: catalog-only entries are never added.
/// </summary>
public sealed class CharacterSkillSnapshotEnricher
{
    public CharacterSkillSnapshot Enrich(
        CharacterSkillSnapshot observed,
        SkillReferenceCatalog? catalog)
    {
        ArgumentNullException.ThrowIfNull(observed);

        if (catalog is null || catalog.Count == 0)
            return observed;

        var enriched = observed.Skills.Select(skill =>
        {
            if (!catalog.TryGet(skill.SkillId, out var reference) || reference is null)
                return skill;

            return new CharacterSkill(
                skill.SkillId,
                skill.Level,
                skill.Name ?? reference.Name,
                skill.UiIconFile ?? reference.UiIconFile);
        });

        return new CharacterSkillSnapshot(
            observed.CharacterName,
            enriched,
            observed.CapturedAt);
    }
}
