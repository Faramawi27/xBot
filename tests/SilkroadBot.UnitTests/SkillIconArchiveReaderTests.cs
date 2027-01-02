using System.Buffers.Binary;
using System.Text;
using SilkroadBot.Application.Skills;

namespace SilkroadBot.UnitTests;

public sealed class SkillIconArchiveReaderTests
{
    [Fact]
    public void TryReadDds_UsesRequestedIconWhenPresent()
    {
        var expected = CreateDdj(0x11);
        var path = CreateArchive(("fire.ddj", expected), (SkillIconArchiveReader.DefaultIconArchivePath["icon/".Length..], CreateDdj(0x22)));

        try
        {
            using var archive = new Pk2ReadOnlyArchive(path);
            var result = SkillIconArchiveReader.TryReadDds(
                archive, "icon/fire.ddj", out var dds, out var usedDefault, out var error);

            Assert.True(result, error);
            Assert.False(usedDefault);
            Assert.Equal((byte)0x11, dds[DdjPayloadReader.JoyMaxHeaderLength + 128]);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void TryReadDds_FallsBackWhenRequestedIconIsMissing()
    {
        var path = CreateArchive(("icon_default.ddj", CreateDdj(0x33)));

        try
        {
            using var archive = new Pk2ReadOnlyArchive(path);
            var result = SkillIconArchiveReader.TryReadDds(
                archive, "icon/missing.ddj", out var dds, out var usedDefault, out var error);

            Assert.True(result, error);
            Assert.True(usedDefault);
            Assert.Equal((byte)0x33, dds[DdjPayloadReader.JoyMaxHeaderLength + 128]);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void TryReadDds_ReportsMissingDefaultIcon()
    {
        var path = CreateArchive(("another.ddj", CreateDdj(0x44)));

        try
        {
            using var archive = new Pk2ReadOnlyArchive(path);
            var result = SkillIconArchiveReader.TryReadDds(
                archive, "icon/missing.ddj", out var dds, out var usedDefault, out var error);

            Assert.False(result);
            Assert.Empty(dds);
            Assert.Contains("default icon could not be read", error, StringComparison.OrdinalIgnoreCase);
        }
        finally { File.Delete(path); }
    }

    private static string CreateArchive(params (string Name, byte[] Content)[] files)
    {
        const int root = 256;
        const int iconDirectory = root + 2560;
        const int dataOffset = iconDirectory + 2560;
        var total = dataOffset + files.Sum(file => file.Content.Length);
        var bytes = new byte[total];
        Encoding.ASCII.GetBytes("JoyMax File Manager!").CopyTo(bytes, 0);
        WriteEntry(bytes, root, 0, 1, "icon", iconDirectory, 0);

        var cursor = dataOffset;
        for (var i = 0; i < files.Length; i++)
        {
            WriteEntry(bytes, iconDirectory, i, 2, files[i].Name, cursor, (uint)files[i].Content.Length);
            files[i].Content.CopyTo(bytes, cursor);
            cursor += files[i].Content.Length;
        }

        var path = Path.Combine(Path.GetTempPath(), $"xbot-icon-{Guid.NewGuid():N}.pk2");
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private static void WriteEntry(byte[] archive, int block, int index, byte type, string name, int position, uint size)
    {
        var offset = block + index * 128;
        archive[offset] = type;
        Encoding.UTF8.GetBytes(name).CopyTo(archive, offset + 1);
        BinaryPrimitives.WriteUInt64LittleEndian(archive.AsSpan(offset + 106, 8), (ulong)position);
        BinaryPrimitives.WriteUInt32LittleEndian(archive.AsSpan(offset + 114, 4), size);
    }

    private static byte[] CreateDdj(byte marker)
    {
        var ddj = new byte[20 + 128 + 8];
        var dds = ddj.AsSpan(20);
        "DDS "u8.CopyTo(dds);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.Slice(4, 4), 124);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.Slice(12, 4), 4);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.Slice(16, 4), 4);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.Slice(76, 4), 32);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.Slice(80, 4), 4);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.Slice(84, 4), 0x31545844);
        dds[128] = marker;
        return ddj;
    }
}
