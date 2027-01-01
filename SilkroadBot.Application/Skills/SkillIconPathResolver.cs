namespace SilkroadBot.Application.Skills;

/// <summary>
/// Normalizes skill icon names supplied by client reference data before they are
/// passed to a Media.pk2 asset reader. This class does not read files or archives.
/// </summary>
public static class SkillIconPathResolver
{
    public const string DefaultIconFileName = "icon_default.ddj";

    public static bool TryNormalize(string? iconFileName, out string normalizedPath)
    {
        normalizedPath = DefaultIconFileName;

        if (string.IsNullOrWhiteSpace(iconFileName))
            return false;

        var candidate = iconFileName.Trim().Replace('\\', '/');

        while (candidate.StartsWith("./", StringComparison.Ordinal))
            candidate = candidate[2..];

        if (candidate.StartsWith("/", StringComparison.Ordinal) ||
            candidate.Contains(':', StringComparison.Ordinal))
            return false;

        if (candidate.StartsWith("icon/", StringComparison.OrdinalIgnoreCase))
            candidate = candidate[5..];

        if (candidate.Length == 0 ||
            candidate.Split('/').Any(segment =>
                segment.Length == 0 || segment is "." or ".."))
            return false;

        if (!candidate.EndsWith(".ddj", StringComparison.OrdinalIgnoreCase))
            return false;

        if (candidate.Any(char.IsControl))
            return false;

        normalizedPath = $"icon/{candidate}";
        return true;
    }

    public static string GetPathOrDefault(string? iconFileName) =>
        TryNormalize(iconFileName, out var normalized)
            ? normalized
            : $"icon/{DefaultIconFileName}";
}
