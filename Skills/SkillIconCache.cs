using SilkroadBot.Application.Skills;
using System.IO;
using System.Windows.Media.Imaging;

namespace SilkroadBot.Skills;

/// <summary>
/// Small, thread-safe LRU cache for frozen skill icon bitmaps.
/// Cache keys include the archive's canonical path, size, last-write timestamp,
/// and normalized entry path so replacing a client archive cannot reuse stale icons.
/// </summary>
public sealed class SkillIconCache
{
    public const int DefaultCapacity = 256;

    /// <summary>Application-wide cache shared by skill-related views.</summary>
    public static SkillIconCache Shared { get; } = new();

    private readonly object sync = new();
    private readonly int capacity;
    private readonly Dictionary<CacheKey, LinkedListNode<CacheEntry>> entries = new();
    private readonly LinkedList<CacheEntry> recency = new();

    public SkillIconCache(int capacity = DefaultCapacity)
    {
        if (capacity < 1)
            throw new ArgumentOutOfRangeException(nameof(capacity));

        this.capacity = capacity;
    }

    public bool TryGet(string archivePath, string entryPath, out BitmapSource? bitmap)
    {
        bitmap = null;
        if (!TryCreateKey(archivePath, entryPath, out var key))
            return false;

        lock (sync)
        {
            if (!entries.TryGetValue(key, out var node))
                return false;

            recency.Remove(node);
            recency.AddFirst(node);
            bitmap = node.Value.Bitmap;
            return true;
        }
    }

    public bool TryAdd(string archivePath, string entryPath, BitmapSource bitmap)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        if (!bitmap.IsFrozen || !TryCreateKey(archivePath, entryPath, out var key))
            return false;

        lock (sync)
        {
            if (entries.TryGetValue(key, out var existing))
            {
                existing.Value = new CacheEntry(key, bitmap);
                recency.Remove(existing);
                recency.AddFirst(existing);
                return true;
            }

            var node = recency.AddFirst(new CacheEntry(key, bitmap));
            entries.Add(key, node);

            while (entries.Count > capacity)
            {
                var oldest = recency.Last!;
                recency.RemoveLast();
                entries.Remove(oldest.Value.Key);
            }
        }

        return true;
    }

    public void Clear()
    {
        lock (sync)
        {
            entries.Clear();
            recency.Clear();
        }
    }

    private static bool TryCreateKey(string archivePath, string entryPath, out CacheKey key)
    {
        key = default;
        if (string.IsNullOrWhiteSpace(archivePath) || string.IsNullOrWhiteSpace(entryPath))
            return false;

        try
        {
            var fullPath = Path.GetFullPath(archivePath);
            var info = new FileInfo(fullPath);
            if (!info.Exists)
                return false;

            if (!SkillIconPathResolver.TryNormalize(entryPath, out var normalizedEntry))
                return false;

            key = new CacheKey(
                fullPath,
                info.Length,
                info.LastWriteTimeUtc.Ticks,
                normalizedEntry.ToUpperInvariant());
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException || ex is IOException ||
                                   ex is UnauthorizedAccessException || ex is NotSupportedException)
        {
            return false;
        }
    }

    private readonly record struct CacheKey(
        string ArchivePath,
        long ArchiveLength,
        long ArchiveLastWriteUtcTicks,
        string EntryPath);

    private sealed record CacheEntry(CacheKey Key, BitmapSource Bitmap);
}
