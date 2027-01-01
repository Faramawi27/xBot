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

    private static string CreateArchive(byte[] fileContent, bool encrypted = false)
    {
        const int rootBlockOffset = 256;
        const int childBlockOffset = rootBlockOffset + 2560;
        const int fileOffset = childBlockOffset + 2560;

        var bytes = new byte[fileOffset + fileContent.Length];
        Encoding.UTF8.GetBytes("Joymax Pak File").CopyTo(bytes, 0);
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
}
