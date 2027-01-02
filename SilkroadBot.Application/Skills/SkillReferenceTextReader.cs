using System.Globalization;

namespace SilkroadBot.Application.Skills;

/// <summary>
/// Reads a tabular skill-reference export using an explicit caller-supplied column
/// mapping. This is not a parser for proprietary client reference files.
/// </summary>
public static class SkillReferenceTextReader
{
    public static bool TryRead(
        TextReader? reader,
        SkillReferenceTextLayout? layout,
        out SkillReferenceCatalog? catalog,
        out string error)
    {
        catalog = null;
        error = string.Empty;

        if (reader is null || layout is null || !layout.IsValid)
        {
            error = "A reader and a valid column layout are required.";
            return false;
        }

        var requiredColumn = Math.Max(
            layout.SkillIdColumn,
            Math.Max(layout.NameColumn, layout.UiIconFileColumn));
        var entries = new List<SkillReferenceMetadata>();
        var lineNumber = 0;

        try
        {
            while (reader.ReadLine() is { } line)
            {
                lineNumber++;
                if (lineNumber == 1)
                    line = line.TrimStart('\uFEFF');

                if (string.IsNullOrWhiteSpace(line))
                    continue;

                if (layout.HasHeader && lineNumber == 1)
                    continue;

                var columns = line.Split(layout.Delimiter);
                if (columns.Length <= requiredColumn)
                {
                    error = $"Line {lineNumber} has {columns.Length} columns; column {requiredColumn} is required.";
                    return false;
                }

                var idText = columns[layout.SkillIdColumn].Trim();
                if (!int.TryParse(idText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var skillId))
                {
                    error = $"Line {lineNumber} contains an invalid skill ID.";
                    return false;
                }

                var name = columns[layout.NameColumn].Trim();
                var icon = columns[layout.UiIconFileColumn].Trim();
                entries.Add(new SkillReferenceMetadata(
                    skillId,
                    name,
                    icon.Length == 0 ? null : icon));
            }
        }
        catch (IOException exception)
        {
            error = $"Unable to read skill reference data: {exception.Message}";
            return false;
        }

        if (entries.Count == 0)
        {
            error = "No skill reference rows were found.";
            return false;
        }

        if (!SkillReferenceCatalog.TryCreate(entries, out catalog, out var catalogError))
        {
            error = catalogError;
            return false;
        }

        return true;
    }
}
