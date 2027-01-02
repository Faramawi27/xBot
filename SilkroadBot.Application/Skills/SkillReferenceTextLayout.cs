namespace SilkroadBot.Application.Skills;

/// <summary>
/// Explicit column mapping for a tabular skill reference export.
/// Column positions are zero-based; no client file layout is assumed.
/// </summary>
public sealed record SkillReferenceTextLayout(
    int SkillIdColumn,
    int NameColumn,
    int UiIconFileColumn,
    char Delimiter = '\t',
    bool HasHeader = false)
{
    public bool IsValid =>
        SkillIdColumn >= 0 &&
        NameColumn >= 0 &&
        UiIconFileColumn >= 0 &&
        SkillIdColumn != NameColumn &&
        SkillIdColumn != UiIconFileColumn &&
        NameColumn != UiIconFileColumn &&
        Delimiter != '\r' &&
        Delimiter != '\n' &&
        Delimiter != '\0';
}
