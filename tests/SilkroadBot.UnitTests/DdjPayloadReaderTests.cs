using System.Buffers.Binary;
using SilkroadBot.Application.Skills;

namespace SilkroadBot.UnitTests;

public sealed class DdjPayloadReaderTests
{
    [Fact]
    public void TryExtractDds_ExtractsValidDdsPayloadAfterJoyMaxHeader()
    {
        var ddj = CreateDdj(width: 24, height: 24);

        var result = DdjPayloadReader.TryExtractDds(ddj, out var dds, out var error);

        Assert.True(result);
        Assert.Empty(error);
        Assert.Equal("DDS "u8.ToArray(), dds[..4]);
        Assert.Equal(24u, BinaryPrimitives.ReadUInt32LittleEndian(dds.AsSpan(16, 4)));
        Assert.Equal(24u, BinaryPrimitives.ReadUInt32LittleEndian(dds.AsSpan(12, 4)));
        Assert.Equal(ddj.Length - DdjPayloadReader.JoyMaxHeaderLength, dds.Length);
    }

    [Fact]
    public void TryExtractDds_RejectsTooSmallInput()
    {
        var result = DdjPayloadReader.TryExtractDds(
            new byte[DdjPayloadReader.JoyMaxHeaderLength + DdjPayloadReader.DdsHeaderLength - 1],
            out var dds,
            out var error);

        Assert.False(result);
        Assert.Empty(dds);
        Assert.Contains("too small", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TryExtractDds_RejectsMissingDdsSignature()
    {
        var ddj = CreateDdj(24, 24);
        ddj[DdjPayloadReader.JoyMaxHeaderLength] = (byte)'X';

        var result = DdjPayloadReader.TryExtractDds(ddj, out var dds, out var error);

        Assert.False(result);
        Assert.Empty(dds);
        Assert.Contains("signature", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TryExtractDds_RejectsInvalidHeaderStructure()
    {
        var ddj = CreateDdj(24, 24);
        BinaryPrimitives.WriteUInt32LittleEndian(
            ddj.AsSpan(DdjPayloadReader.JoyMaxHeaderLength + 4, 4), 123);

        var result = DdjPayloadReader.TryExtractDds(ddj, out _, out var error);

        Assert.False(result);
        Assert.Contains("structure", error, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(0, 24)]
    [InlineData(24, 0)]
    [InlineData(4097, 24)]
    [InlineData(4096, 4097)]
    public void TryExtractDds_RejectsInvalidOrExcessiveDimensions(uint width, uint height)
    {
        var ddj = CreateDdj(width, height);

        var result = DdjPayloadReader.TryExtractDds(ddj, out var dds, out var error);

        Assert.False(result);
        Assert.Empty(dds);
        Assert.Contains("dimensions", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TryExtractDds_AcceptsMaximumSupportedPixelCount()
    {
        var ddj = CreateDdj(4096, 4096);

        var result = DdjPayloadReader.TryExtractDds(ddj, out var dds, out var error);

        Assert.True(result);
        Assert.Empty(error);
        Assert.NotEmpty(dds);
    }

    private static byte[] CreateDdj(uint width, uint height)
    {
        var blocksWide = Math.Max(1L, ((long)width + 3) / 4);
        var blocksHigh = Math.Max(1L, ((long)height + 3) / 4);
        var payloadLength = checked((int)(blocksWide * blocksHigh * 8));
        var ddj = new byte[DdjPayloadReader.JoyMaxHeaderLength + DdsHeaderReader.HeaderLength + payloadLength];
        var dds = ddj.AsSpan(DdjPayloadReader.JoyMaxHeaderLength);

        "DDS "u8.CopyTo(dds);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.Slice(4, 4), 124);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.Slice(12, 4), height);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.Slice(16, 4), width);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.Slice(76, 4), 32);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.Slice(80, 4), 0x4);
        BinaryPrimitives.WriteUInt32LittleEndian(dds.Slice(84, 4), 0x31545844); // DXT1

        return ddj;
    }
}
