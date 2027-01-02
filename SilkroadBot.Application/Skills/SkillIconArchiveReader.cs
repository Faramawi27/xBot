namespace SilkroadBot.Application.Skills;

/// <summary>
/// Reads a skill icon from a PK2 archive and falls back to the standard icon
/// when the requested entry is absent. The archive remains read-only.
/// </summary>
public static class SkillIconArchiveReader
{
    public const string DefaultIconArchivePath = "icon/icon_default.ddj";

    public static bool TryReadDds(
        Pk2ReadOnlyArchive archive,
        string entryPath,
        out byte[] ddsBytes,
        out bool usedDefaultIcon,
        out string error)
    {
        ArgumentNullException.ThrowIfNull(archive);
        ddsBytes = [];
        usedDefaultIcon = false;
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(entryPath))
        {
            error = "A skill icon archive path is required.";
            return false;
        }

        if (!archive.TryReadFile(entryPath, out var ddjBytes, out var readError))
        {
            if (string.Equals(entryPath, DefaultIconArchivePath, StringComparison.OrdinalIgnoreCase) ||
                !readError.Contains("not found", StringComparison.OrdinalIgnoreCase))
            {
                error = readError;
                return false;
            }

            if (!archive.TryReadFile(DefaultIconArchivePath, out ddjBytes, out var fallbackReadError))
            {
                error = $"Skill icon was not found ({readError}); default icon could not be read ({fallbackReadError}).";
                return false;
            }

            usedDefaultIcon = true;
        }

        if (!DdjPayloadReader.TryExtractDds(ddjBytes, out ddsBytes, out error))
        {
            ddsBytes = [];
            return false;
        }

        return true;
    }
}
