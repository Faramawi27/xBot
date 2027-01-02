using System.Text;
using SilkroadBot.Domain.Navigation;

namespace SilkroadBot.Infrastructure.Navigation;

/// <summary>Reads a user-selected xBot navigation JSON file without modifying it.</summary>
public sealed class NavigationGraphFileReader
{
    public NavigationGraph Read(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        var fullPath = Path.GetFullPath(filePath);
        var info = new FileInfo(fullPath);
        if (!info.Exists)
            throw new FileNotFoundException("Navigation graph file was not found.", fullPath);
        if (info.Length > NavigationGraphJsonReader.MaximumDocumentBytes)
            throw new FormatException("Navigation graph file exceeds the 10 MiB limit.");

        using var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var reader = new StreamReader(stream, new UTF8Encoding(false, true),
            detectEncodingFromByteOrderMarks: true, bufferSize: 4096, leaveOpen: false);
        var json = reader.ReadToEnd();
        return NavigationGraphJsonReader.Read(json);
    }
}
