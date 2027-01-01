using System.Buffers.Binary;
using SilkroadBot.Application.Skills;

namespace SilkroadBot.UnitTests;

public sealed class DdsPixelDecoderTests
{
    [Theory]
    [InlineData("DXT1", 8)]
    [InlineData("DXT3", 16)]
    [InlineData("DXT5", 16)]
    public void TryDecode_DecodesSolidRedBlock(string format, int blockSize)
    {
        var dds = CreateCompressed(format, 4, 4, blockSize);
        // The compressed alpha planes default to zero; make this color-only fixture opaque.
        if (format == "DXT3")
            dds.AsSpan(128, 8).Fill(0xFF);
        else if (format == "DXT5")
        {
            dds[128] = 255;
            dds[129] = 255;
        }

        var colorOffset = format == "DXT1" ? 128 : 136;
        BinaryPrimitives.WriteUInt16LittleEndian(dds.AsSpan(colorOffset, 2), 0xF800);
        BinaryPrimitives.WriteUInt16LittleEndian(dds.AsSpan(colorOffset + 2, 2), 0xF800);

        var ok = DdsPixelDecoder.TryDecode(dds, out var image, out var error);

        Assert.True(ok, error);
        Assert.Equal(4u, image.Width);
        Assert.Equal(4u, image.Height);
        Assert.Equal(64, image.Bgra32.Length);
        for (var i = 0; i < image.Bgra32.Length; i += 4)
        {
            Assert.Equal(0, image.Bgra32[i]);
            Assert.Equal(0, image.Bgra32[i + 1]);
            Assert.Equal(255, image.Bgra32[i + 2]);
            Assert.Equal(255, image.Bgra32[i + 3]);
        }
    }

    [Fact]
    public void TryDecode_Dxt1SupportsTransparentIndex()
    {
        var dds = CreateCompressed("DXT1", 4, 4, 8);
        var offset = 128;
        BinaryPrimitives.WriteUInt16LittleEndian(dds.AsSpan(offset, 2), 0);
        BinaryPrimitives.WriteUInt16LittleEndian(dds.AsSpan(offset + 2, 2), 0xFFFF);
        dds[offset + 4] = 3;

        Assert.True(DdsPixelDecoder.TryDecode(dds, out var image, out var error), error);
        Assert.Equal(0, image.Bgra32[3]);
    }

    [Fact]
    public void TryDecode_Dxt3DecodesExplicitAlpha()
    {
        var dds = CreateCompressed("DXT3", 4, 4, 16);
        var alphaOffset = 128;
        for (var i = 0; i < 8; i++) dds[alphaOffset + i] = 0xF0;
        var colorOffset = 136;
        BinaryPrimitives.WriteUInt16LittleEndian(dds.AsSpan(colorOffset, 2), 0x07E0);
        BinaryPrimitives.WriteUInt16LittleEndian(dds.AsSpan(colorOffset + 2, 2), 0x07E0);

        Assert.True(DdsPixelDecoder.TryDecode(dds, out var image, out var error), error);
        Assert.Equal(0, image.Bgra32[3]);
        Assert.Equal(255, image.Bgra32[7]);
    }

    [Fact]
    public void TryDecode_Rgb32HonorsChannelMasksAndRowPitch()
    {
        var dds = CreateRgb32(1, 2, 8);
        // Stored as BGRA bytes, with four padding bytes after each pixel.
        dds[128] = 10; dds[129] = 20; dds[130] = 30; dds[131] = 40;
        dds[136] = 50; dds[137] = 60; dds[138] = 70; dds[139] = 80;

        Assert.True(DdsPixelDecoder.TryDecode(dds, out var image, out var error), error);
        Assert.Equal(new byte[] { 10, 20, 30, 40, 50, 60, 70, 80 }, image.Bgra32);
    }

    [Fact]
    public void TryDecode_Rgb24ExpandsChannelsAndAddsOpaqueAlpha()
    {
        var dds = CreateBase(1, 1, 3);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(80, 4), 0x40);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(88, 4), 24);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(92, 4), 0xFF0000);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(96, 4), 0x00FF00);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(100, 4), 0x0000FF);
        dds[128] = 0x33; dds[129] = 0x22; dds[130] = 0x11;

        Assert.True(DdsPixelDecoder.TryDecode(dds, out var image, out var error), error);
        Assert.Equal(new byte[] { 0x33, 0x22, 0x11, 255 }, image.Bgra32);
    }

    [Fact]
    public void TryDecode_ClipsPartialEdgeBlocks()
    {
        var dds = CreateCompressed("DXT1", 5, 3, 16);
        for (var block = 0; block < 2; block++)
        {
            var offset = 128 + block * 8;
            BinaryPrimitives.WriteUInt16LittleEndian(dds.AsSpan(offset, 2), 0x001F);
            BinaryPrimitives.WriteUInt16LittleEndian(dds.AsSpan(offset + 2, 2), 0x001F);
        }

        Assert.True(DdsPixelDecoder.TryDecode(dds, out var image, out var error), error);
        Assert.Equal(5 * 3 * 4, image.Bgra32.Length);
    }

    private static byte[] CreateCompressed(string format, int width, int height, int blockBytes)
    {
        var blocksWide = (width + 3) / 4;
        var blocksHigh = (height + 3) / 4;
        var dataLength = blocksWide * blocksHigh * blockBytes;
        var dds = CreateBase(width, height, dataLength);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(80, 4), 4);
        var fourCc = format switch { "DXT1" => 0x31545844u, "DXT3" => 0x33545844u, _ => 0x35545844u };
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(84, 4), fourCc);
        return dds;
    }

    private static byte[] CreateRgb32(int width, int height, int pitch)
    {
        var dds = CreateBase(width, height, pitch * height);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(8, 4), 8);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(20, 4), (uint)pitch);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(80, 4), 0x41);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(88, 4), 32);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(92, 4), 0x00FF0000);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(96, 4), 0x0000FF00);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(100, 4), 0x000000FF);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(104, 4), 0xFF000000);
        return dds;
    }

    private static byte[] CreateBase(int width, int height, int dataLength)
    {
        var dds = new byte[128 + dataLength];
        "DDS "u8.CopyTo(dds);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(4, 4), 124);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(12, 4), (uint)height);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(16, 4), (uint)width);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(76, 4), 32);
        return dds;
    }
}
