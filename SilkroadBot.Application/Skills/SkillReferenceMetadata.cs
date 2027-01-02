namespace SilkroadBot.Application.Skills;

/// <summary>
/// Normalized skill metadata supplied by a client-specific reference-data adapter.
/// This contract deliberately does not assume a particular binary reference format.
/// </summary>
public sealed record SkillReferenceMetadata(
    int SkillId,
    string Name,
    string? UiIconFile)
{
    public string IconArchivePath => SkillIconPathResolver.GetPathOrDefault(UiIconFile);
}
