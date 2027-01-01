using System.Buffers.Binary;
using SilkroadBot.Application.Skills;

namespace SilkroadBot.UnitTests;

public sealed class DdsHeaderReaderTests
{
    [Theory]
    [InlineData("DXT1", DdsPixelFormat.Dxt1, 8)]
    [InlineData("DXT3", DdsPixelFormat.Dxt3, 16)]
    [InlineData("DXT5", DdsPixelFormat.Dxt5, 16)]
    public void TryReadInfo_RecognizesBlockCompression(string fourCc, DdsPixelFormat expected, int blockBytes)
    {
        var dds = CreateCompressedDds(fourCc, 5, 7, blockBytes * 4);

        var result = DdsHeaderReader.TryReadInfo(dds, out var info, out var error);

        Assert.True(result);
        Assert.Empty(error);
        Assert.Equal(expected, info.Format);
        Assert.Equal(5u, info.Width);
        Assert.Equal(7u, info.Height);
        Assert.Equal(blockBytes * 4, info.RequiredDataLength);
    }

    [Fact]
    public void TryReadInfo_RecognizesUncompressedRgba32()
    {
        var dds = CreateRgbDds(3, 2, 32, 12);

        var result = DdsHeaderReader.TryReadInfo(dds, out var info, out var error);

        Assert.True(result);
        Assert.Empty(error);
        Assert.Equal(DdsPixelFormat.Rgba32, info.Format);
        Assert.Equal(12, info.RowPitch);
        Assert.Equal(24, info.RequiredDataLength);
    }

    [Fact]
    public void TryReadInfo_RejectsUnsupportedFourCc()
    {
        var dds = CreateCompressedDds("DXT2", 4, 4, 16);

        var result = DdsHeaderReader.TryReadInfo(dds, out _, out var error);

        Assert.False(result);
        Assert.Contains("not supported", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TryReadInfo_RejectsTruncatedPixelData()
    {
        var dds = CreateCompressedDds("DXT5", 8, 8, 16);

        var result = DdsHeaderReader.TryReadInfo(dds, out _, out var error);

        Assert.False(result);
        Assert.Contains("truncated", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TryReadInfo_RejectsOverlappingRgbMasks()
    {
        var dds = CreateRgbDds(2, 2, 32, 16);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(96, 4), 0x00FF0000);

        var result = DdsHeaderReader.TryReadInfo(dds, out _, out var error);

        Assert.False(result);
        Assert.Contains("masks", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TryReadInfo_RejectsNonContiguousChannelMasks()
    {
        var dds = CreateRgbDds(2, 2, 32, 8);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(92, 4), 0x00F50000);

        var result = DdsHeaderReader.TryReadInfo(dds, out _, out var error);

        Assert.False(result);
        Assert.Contains("masks", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TryReadInfo_RecognizesUncompressedRgb24()
    {
        var dds = CreateRgbDds(2, 1, 24, 6);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(104, 4), 0);

        var result = DdsHeaderReader.TryReadInfo(dds, out var info, out var error);

        Assert.True(result, error);
        Assert.Equal(DdsPixelFormat.Rgb24, info.Format);
        Assert.Equal(6, info.RowPitch);
        Assert.Equal(6, info.RequiredDataLength);
    }

    [Fact]
    public void TryReadInfo_RejectsInvalidPitch()
    {
        var dds = CreateRgbDds(4, 2, 32, 4);

        var result = DdsHeaderReader.TryReadInfo(dds, out _, out var error);

        Assert.False(result);
        Assert.Contains("pitch", error, StringComparison.OrdinalIgnoreCase);
    }

    private static byte[] CreateCompressedDds(string fourCc, uint width, uint height, int payloadLength)
    {
        var dds = CreateBase(width, height, payloadLength);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(80, 4), 0x4);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(84, 4), fourCc switch
        {
            "DXT1" => 0x31545844,
            "DXT2" => 0x32545844,
            "DXT3" => 0x33545844,
            "DXT5" => 0x35545844,
            _ => 0
        });
        return dds;
    }

    private static byte[] CreateRgbDds(uint width, uint height, uint bits, int pitch)
    {
        var dds = CreateBase(width, height, pitch * (int)height);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(8, 4), 0x8);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(20, 4), (uint)pitch);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(80, 4), 0x41);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(88, 4), bits);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(92, 4), 0x00FF0000);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(96, 4), 0x0000FF00);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(100, 4), 0x000000FF);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(104, 4), 0xFF000000);
        return dds;
    }

    private static byte[] CreateBase(uint width, uint height, int payloadLength)
    {
        var dds = new byte[DdsHeaderReader.HeaderLength + payloadLength];
        "DDS "u8.CopyTo(dds);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(4, 4), 124);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(12, 4), height);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(16, 4), width);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(76, 4), 32);
        return dds;
    }
}
