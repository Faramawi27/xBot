using System.Buffers.Binary;
using System.Text;

namespace SilkroadBot.Application.Skills;

/// <summary>
/// Minimal read-only reader for unencrypted Silkroad PK2 archives.
/// It exposes no archive mutation operations.
/// </summary>
public sealed class Pk2ReadOnlyArchive : IDisposable
{
    private const int HeaderSize = 256;
    private const int BlockSize = 2560;
    private const int EntrySize = 128;
    private const int EntriesPerBlock = 20;
    private const int NameLength = 89;
    private const int PositionOffset = 106;
    private const int SizeOffset = 114;
    private const int NextChainOffset = 118;
    private const int MaximumDirectoryDepth = 64;
    private const int MaximumBlocksPerLookup = 100_000;
    public const int MaximumFileSize = 16 * 1024 * 1024;

    private readonly FileStream _stream;
    private readonly object _sync = new();
    private bool _disposed;

    public string ArchivePath { get; }

    public bool IsEncrypted { get; }

    public Pk2ReadOnlyArchive(string archivePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(archivePath);
        if (!File.Exists(archivePath))
            throw new FileNotFoundException("PK2 archive was not found.", archivePath);

        _stream = new FileStream(archivePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        ArchivePath = Path.GetFullPath(archivePath);

        try
        {
            if (_stream.Length < HeaderSize + BlockSize)
                throw new InvalidDataException("PK2 archive is too small.");

            var header = ReadAt(0, HeaderSize);
            var signature = Encoding.ASCII.GetString(header, 0, 20);
            if (!string.Equals(signature, "JoyMax File Manager!", StringComparison.Ordinal))
                throw new InvalidDataException("PK2 header signature is invalid.");

            IsEncrypted = header[34] != 0;
            if (IsEncrypted)
                throw new NotSupportedException("This PK2 archive is encrypted. Encrypted index support is not implemented yet.");
        }
        catch
        {
            _stream.Dispose();
            throw;
        }
    }

    /// <summary>Reads a file by its archive-relative path, without modifying the archive.</summary>
    public bool TryReadFile(string entryPath, out byte[] content, out string error)
    {
        content = [];
        error = string.Empty;

        if (!TryNormalizeEntryPath(entryPath, out var segments))
        {
            error = "The PK2 entry path is invalid.";
            return false;
        }

        lock (_sync)
        {
            if (_disposed)
            {
                error = "The PK2 archive is closed.";
                return false;
            }

            try
            {
                var directoryBlock = 256L;
                for (var segmentIndex = 0; segmentIndex < segments.Length; segmentIndex++)
                {
                    var entry = FindEntry(directoryBlock, segments[segmentIndex]);
                    if (entry is null)
                    {
                        error = "The requested PK2 entry was not found.";
                        return false;
                    }

                    var isLast = segmentIndex == segments.Length - 1;
                    if (isLast)
                    {
                        if (entry.Value.Type != 2)
                        {
                            error = "The requested PK2 entry is not a file.";
                            return false;
                        }

                        if (entry.Value.Size > MaximumFileSize)
                        {
                            error = "The PK2 entry exceeds the maximum supported file size.";
                            return false;
                        }

                        if (entry.Value.Size == 0)
                        {
                            content = [];
                            return true;
                        }

                        if (!IsRangeValid(entry.Value.Position, entry.Value.Size))
                        {
                            error = "The PK2 file data points outside the archive.";
                            return false;
                        }

                        content = ReadAt(checked((long)entry.Value.Position), checked((int)entry.Value.Size));
                        return true;
                    }

                    if (entry.Value.Type != 1)
                    {
                        error = "A parent PK2 path segment is not a directory.";
                        return false;
                    }

                    if (!IsRangeValid(entry.Value.Position, BlockSize))
                    {
                        error = "The PK2 directory points outside the archive.";
                        return false;
                    }

                    directoryBlock = checked((long)entry.Value.Position);
                    if (segmentIndex >= MaximumDirectoryDepth)
                    {
                        error = "The PK2 directory nesting limit was exceeded.";
                        return false;
                    }
                }
            }
            catch (InvalidDataException ex)
            {
                error = ex.Message;
                return false;
            }
            catch (OverflowException)
            {
                error = "The PK2 archive contains an invalid offset or size.";
                return false;
            }
        }

        error = "The requested PK2 entry was not found.";
        return false;
    }

    private Pk2Entry? FindEntry(long firstBlockOffset, string name)
    {
        var visited = new HashSet<long>();
        var blockOffset = firstBlockOffset;

        for (var blockCount = 0; blockCount < MaximumBlocksPerLookup; blockCount++)
        {
            if (!visited.Add(blockOffset))
                throw new InvalidDataException("The PK2 directory chain contains a cycle.");

            if (!IsRangeValid((ulong)blockOffset, BlockSize))
                throw new InvalidDataException("A PK2 directory block points outside the archive.");

            var block = ReadAt(blockOffset, BlockSize);
            for (var index = 0; index < EntriesPerBlock; index++)
            {
                var entry = block.AsSpan(index * EntrySize, EntrySize);
                var type = entry[0];
                if (type is not (1 or 2))
                    continue;

                var nameBytes = entry.Slice(1, NameLength);
                var zeroIndex = nameBytes.IndexOf((byte)0);
                if (zeroIndex >= 0)
                    nameBytes = nameBytes[..zeroIndex];

                var entryName = Encoding.UTF8.GetString(nameBytes);
                if (!string.Equals(entryName, name, StringComparison.OrdinalIgnoreCase))
                    continue;

                var position = BinaryPrimitives.ReadUInt64LittleEndian(entry.Slice(PositionOffset, 8));
                var size = BinaryPrimitives.ReadUInt32LittleEndian(entry.Slice(SizeOffset, 4));
                return new Pk2Entry(type, position, size);
            }

            var chainEntry = block.AsSpan(19 * EntrySize, EntrySize);
            var nextBlock = BinaryPrimitives.ReadUInt64LittleEndian(chainEntry.Slice(NextChainOffset, 8));
            if (nextBlock == 0)
                return null;

            if (nextBlock > long.MaxValue)
                throw new InvalidDataException("The PK2 directory chain contains an invalid offset.");

            blockOffset = (long)nextBlock;
        }

        throw new InvalidDataException("The PK2 directory chain exceeds the lookup limit.");
    }

    private bool IsRangeValid(ulong offset, uint length)
    {
        if (offset > long.MaxValue)
            return false;

        return IsRangeValid(offset, (long)length);
    }

    private bool IsRangeValid(ulong offset, int length)
    {
        if (offset > long.MaxValue || length < 0)
            return false;

        return IsRangeValid(offset, (long)length);
    }

    private bool IsRangeValid(ulong offset, long length)
    {
        return offset <= (ulong)_stream.Length &&
               length >= 0 &&
               (ulong)length <= (ulong)_stream.Length - offset;
    }

    private byte[] ReadAt(long offset, int count)
    {
        if (offset < 0 || count < 0 || offset > _stream.Length - count)
            throw new InvalidDataException("The PK2 archive contains an out-of-range read.");

        var buffer = new byte[count];
        _stream.Position = offset;
        _stream.ReadExactly(buffer);
        return buffer;
    }

    private static bool TryNormalizeEntryPath(string? path, out string[] segments)
    {
        segments = [];
        if (string.IsNullOrWhiteSpace(path))
            return false;

        var normalized = path.Replace('\\', '/');
        if (normalized.StartsWith('/') || normalized.Length == 0 ||
            normalized.Contains(':') || normalized.Any(char.IsControl))
            return false;

        var parts = normalized.Split('/');
        if (parts.Any(part => part.Length == 0 || part is "." or ".."))
            return false;

        segments = parts;
        return true;
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
                return;

            _disposed = true;
            _stream.Dispose();
        }
    }

    private readonly record struct Pk2Entry(byte Type, ulong Position, uint Size);
}
