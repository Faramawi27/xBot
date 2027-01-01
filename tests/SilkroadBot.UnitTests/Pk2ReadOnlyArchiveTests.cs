using System.Buffers.Binary;
using System.Text;
using SilkroadBot.Application.Skills;

namespace SilkroadBot.UnitTests;

public sealed class Pk2ReadOnlyArchiveTests
{
    [Fact]
    public void TryReadFile_ReadsNestedFileFromArchive()
    {
        var expected = new byte[] { 1, 2, 3, 4, 5 };
        var path = CreateArchive(expected);

        try
        {
            using var archive = new Pk2ReadOnlyArchive(path);

            var result = archive.TryReadFile("icon/icon_default.ddj", out var actual, out var error);

            Assert.True(result);
            Assert.Empty(error);
            Assert.Equal(expected, actual);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void TryReadFile_AcceptsWindowsSeparatorsAndCaseDifferences()
    {
        var expected = new byte[] { 9, 8, 7 };
        var path = CreateArchive(expected);

        try
        {
            using var archive = new Pk2ReadOnlyArchive(path);

            var result = archive.TryReadFile(@"ICON\ICON_DEFAULT.DDJ", out var actual, out var error);

            Assert.True(result);
            Assert.Empty(error);
            Assert.Equal(expected, actual);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData("../secret.ddj")]
    [InlineData("/icon/icon_default.ddj")]
    [InlineData(@"\icon\icon_default.ddj")]
    [InlineData("icon//icon_default.ddj")]
    [InlineData("icon/./icon_default.ddj")]
    public void TryReadFile_RejectsUnsafePaths(string entryPath)
    {
        var path = CreateArchive([1]);

        try
        {
            using var archive = new Pk2ReadOnlyArchive(path);

            var result = archive.TryReadFile(entryPath, out var actual, out var error);

            Assert.False(result);
            Assert.Empty(actual);
            Assert.Contains("path", error, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Constructor_RejectsEncryptedArchive()
    {
        var path = CreateArchive([1], encrypted: true);

        try
        {
            Assert.Throws<NotSupportedException>(() => new Pk2ReadOnlyArchive(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Constructor_ReleasesFileHandleWhenEncryptedArchiveIsRejected()
    {
        var path = CreateArchive([1], encrypted: true);
        try
        {
            Assert.Throws<NotSupportedException>(() => new Pk2ReadOnlyArchive(path));

            using var exclusive = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            Assert.True(exclusive.CanRead);
            Assert.True(exclusive.CanWrite);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void TryReadFile_ReportsMissingEntry()
    {
        var path = CreateArchive([1]);

        try
        {
            using var archive = new Pk2ReadOnlyArchive(path);

            var result = archive.TryReadFile("icon/missing.ddj", out var actual, out var error);

            Assert.False(result);
            Assert.Empty(actual);
            Assert.Contains("not found", error, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void TryReadFile_RejectsDirectoryChainCycle()
    {
        const int root = 256;
        const int child = root + 2560;
        var bytes = new byte[child + 2560];
        Encoding.ASCII.GetBytes("JoyMax File Manager!").CopyTo(bytes, 0);
        WriteEntry(bytes, root, 0, 1, "icon", child, 0);
        BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(child + (19 * 128) + 118, 8), child);
        var path = WriteTempArchive(bytes);

        try
        {
            using var archive = new Pk2ReadOnlyArchive(path);
            Assert.False(archive.TryReadFile("icon/missing.ddj", out var actual, out var error));
            Assert.Empty(actual);
            Assert.Contains("cycle", error, StringComparison.OrdinalIgnoreCase);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void TryReadFile_RejectsFilesAboveMaximumSupportedSize()
    {
        const int root = 256;
        const int child = root + 2560;
        var bytes = new byte[child + 2560];
        Encoding.ASCII.GetBytes("JoyMax File Manager!").CopyTo(bytes, 0);
        WriteEntry(bytes, root, 0, 1, "icon", child, 0);
        WriteEntry(bytes, child, 0, 2, "oversized.ddj", child + 2560, (uint)Pk2ReadOnlyArchive.MaximumFileSize + 1);
        var path = WriteTempArchive(bytes);

        try
        {
            using var archive = new Pk2ReadOnlyArchive(path);
            Assert.False(archive.TryReadFile("icon/oversized.ddj", out var actual, out var error));
            Assert.Empty(actual);
            Assert.Contains("maximum", error, StringComparison.OrdinalIgnoreCase);
        }
        finally { File.Delete(path); }
    }


    [Fact]
    public void TryReadFile_ReadsFullEightyNineByteEntryName()
    {
        var longName = new string('a', 82) + ".ddj";
        var payload = new byte[] { 6, 5, 4 };
        const int root = 256;
        const int child = root + 2560;
        const int fileOffset = child + 2560;
        var bytes = new byte[fileOffset + payload.Length];
        Encoding.ASCII.GetBytes("JoyMax File Manager!").CopyTo(bytes, 0);
        WriteEntry(bytes, root, 0, 1, "icon", child, 0);
        WriteEntry(bytes, child, 0, 2, longName, fileOffset, (uint)payload.Length);
        payload.CopyTo(bytes, fileOffset);
        var path = WriteTempArchive(bytes);

        try
        {
            using var archive = new Pk2ReadOnlyArchive(path);
            Assert.True(archive.TryReadFile("icon/" + longName, out var actual, out var error), error);
            Assert.Equal(payload, actual);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Constructor_RejectsInvalidHeaderSignature()
    {
        var path = CreateArchive([1]);
        try
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None))
            {
                stream.Position = 0;
                stream.Write(Encoding.ASCII.GetBytes("Not a PK2 archive!!!"));
            }

            Assert.Throws<InvalidDataException>(() => new Pk2ReadOnlyArchive(path));
        }
        finally { File.Delete(path); }
    }

    private static string CreateArchive(byte[] fileContent, bool encrypted = false)
    {
        const int rootBlockOffset = 256;
        const int childBlockOffset = rootBlockOffset + 2560;
        const int fileOffset = childBlockOffset + 2560;

        var bytes = new byte[fileOffset + fileContent.Length];
        Encoding.ASCII.GetBytes("JoyMax File Manager!").CopyTo(bytes, 0);
        bytes[34] = encrypted ? (byte)1 : (byte)0;

        WriteEntry(bytes, rootBlockOffset, 0, 1, "icon", childBlockOffset, 0);
        WriteEntry(bytes, childBlockOffset, 0, 2, "icon_default.ddj", fileOffset, (uint)fileContent.Length);
        fileContent.CopyTo(bytes, fileOffset);

        var path = Path.Combine(Path.GetTempPath(), $"xbot-pk2-{Guid.NewGuid():N}.pk2");
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private static void WriteEntry(
        byte[] archive,
        int blockOffset,
        int index,
        byte type,
        string name,
        int position,
        uint size)
    {
        var entryOffset = blockOffset + (index * 128);
        archive[entryOffset] = type;
        Encoding.UTF8.GetBytes(name).CopyTo(archive, entryOffset + 1);
        BinaryPrimitives.WriteUInt64LittleEndian(archive.AsSpan(entryOffset + 106, 8), (ulong)position);
        BinaryPrimitives.WriteUInt32LittleEndian(archive.AsSpan(entryOffset + 114, 4), size);
    }

    [Fact]
    public void TryReadFile_FollowsChainedDirectoryBlocks()
    {
        const int root = 256;
        const int child = root + 2560;
        const int chained = child + 2560;
        const int fileOffset = chained + 2560;
        var payload = new byte[] { 4, 3, 2, 1 };
        var bytes = new byte[fileOffset + payload.Length];
        Encoding.ASCII.GetBytes("JoyMax File Manager!").CopyTo(bytes, 0);
        WriteEntry(bytes, root, 0, 1, "icon", child, 0);
        BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(child + (19 * 128) + 118, 8), chained);
        WriteEntry(bytes, chained, 0, 2, "icon_default.ddj", fileOffset, (uint)payload.Length);
        payload.CopyTo(bytes, fileOffset);
        var path = WriteTempArchive(bytes);

        try
        {
            using var archive = new Pk2ReadOnlyArchive(path);
            Assert.True(archive.TryReadFile("icon/icon_default.ddj", out var actual, out var error), error);
            Assert.Equal(payload, actual);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void TryReadFile_RejectsDirectoryPointerOutsideArchive()
    {
        var path = CreateArchive([1]);
        try
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None))
            {
                stream.Position = 256 + 106;
                stream.Write(BitConverter.GetBytes((ulong)ulong.MaxValue));
            }

            using var archive = new Pk2ReadOnlyArchive(path);
            Assert.False(archive.TryReadFile("icon/icon_default.ddj", out var actual, out var error));
            Assert.Empty(actual);
            Assert.Contains("outside", error, StringComparison.OrdinalIgnoreCase);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void TryReadFile_RejectsFileDataOutsideArchive()
    {
        var path = CreateArchive([1]);
        try
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None))
            {
                stream.Position = 2816 + 106;
                stream.Write(BitConverter.GetBytes((ulong)ulong.MaxValue));
            }

            using var archive = new Pk2ReadOnlyArchive(path);
            Assert.False(archive.TryReadFile("icon/icon_default.ddj", out var actual, out var error));
            Assert.Empty(actual);
            Assert.Contains("outside", error, StringComparison.OrdinalIgnoreCase);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void TryReadFile_ReturnsClosedErrorAfterDispose()
    {
        var path = CreateArchive([1]);
        try
        {
            var archive = new Pk2ReadOnlyArchive(path);
            archive.Dispose();

            Assert.False(archive.TryReadFile("icon/icon_default.ddj", out var actual, out var error));
            Assert.Empty(actual);
            Assert.Contains("closed", error, StringComparison.OrdinalIgnoreCase);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task TryReadFile_IsSafeWhenDisposeRunsConcurrently()
    {
        var path = CreateArchive([1, 2, 3, 4]);
        try
        {
            var archive = new Pk2ReadOnlyArchive(path);
            using var start = new ManualResetEventSlim(false);

            var readers = Enumerable.Range(0, 8).Select(_ => Task.Run(() =>
            {
                start.Wait();
                for (var i = 0; i < 100; i++)
                {
                    var result = archive.TryReadFile("icon/icon_default.ddj", out var content, out var error);
                    if (result)
                        Assert.Equal(new byte[] { 1, 2, 3, 4 }, content);
                    else
                        Assert.Contains("closed", error, StringComparison.OrdinalIgnoreCase);
                }
            })).ToArray();

            var disposer = Task.Run(() =>
            {
                start.Wait();
                archive.Dispose();
            });

            start.Set();
            await Task.WhenAll(readers.Append(disposer));
            archive.Dispose();
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static string WriteTempArchive(byte[] bytes)
    {
        var path = Path.Combine(Path.GetTempPath(), $"xbot-pk2-{Guid.NewGuid():N}.pk2");
        File.WriteAllBytes(path, bytes);
        return path;
    }

}
