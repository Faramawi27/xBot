namespace SilkroadBot.Application.Skills;

/// <summary>
/// Decodes supported DDS payloads into a tightly packed 32-bit BGRA pixel buffer.
/// The decoder is independent of WPF so the application layer stays UI-framework agnostic.
/// </summary>
public static class DdsPixelDecoder
{
    public readonly record struct DecodedImage(uint Width, uint Height, byte[] Bgra32);

    public static bool TryDecode(
        ReadOnlySpan<byte> dds,
        out DecodedImage image,
        out string error)
    {
        image = default;
        if (!DdsHeaderReader.TryReadInfo(dds, out var info, out error))
            return false;

        var pixelCount = checked((int)((long)info.Width * info.Height));
        var output = new byte[checked(pixelCount * 4)];
        var pixels = dds.Slice(info.DataOffset, info.RequiredDataLength);

        switch (info.Format)
        {
            case DdsPixelFormat.Dxt1:
            case DdsPixelFormat.Dxt3:
            case DdsPixelFormat.Dxt5:
                DecodeBlocks(pixels, info, output);
                break;
            case DdsPixelFormat.Rgb24:
            case DdsPixelFormat.Rgba32:
                DecodeRgb(pixels, dds, info, output);
                break;
            default:
                error = "The DDS pixel format is not supported by the decoder.";
                return false;
        }

        image = new DecodedImage(info.Width, info.Height, output);
        error = string.Empty;
        return true;
    }

    private static void DecodeBlocks(ReadOnlySpan<byte> data, DdsImageInfo info, Span<byte> output)
    {
        var blockBytes = info.Format == DdsPixelFormat.Dxt1 ? 8 : 16;
        var blocksWide = ((int)info.Width + 3) / 4;
        var blocksHigh = ((int)info.Height + 3) / 4;
        var offset = 0;

        for (var by = 0; by < blocksHigh; by++)
        for (var bx = 0; bx < blocksWide; bx++)
        {
            var block = data.Slice(offset, blockBytes);
            offset += blockBytes;
            var colorOffset = info.Format == DdsPixelFormat.Dxt1 ? 0 : 8;
            DecodeColorBlock(block.Slice(colorOffset, 8), info.Format == DdsPixelFormat.Dxt1,
                bx, by, info.Width, info.Height, output,
                info.Format == DdsPixelFormat.Dxt1 ? default : stackalloc byte[16]);

            if (info.Format == DdsPixelFormat.Dxt3)
                DecodeDxt3Alpha(block[..8], bx, by, info.Width, info.Height, output);
            else if (info.Format == DdsPixelFormat.Dxt5)
                DecodeDxt5Alpha(block[..8], bx, by, info.Width, info.Height, output);
        }
    }

    private static void DecodeColorBlock(
        ReadOnlySpan<byte> block,
        bool allowTransparent,
        int blockX,
        int blockY,
        uint width,
        uint height,
        Span<byte> output,
        Span<byte> unusedAlpha)
    {
        var c0 = (ushort)(block[0] | block[1] << 8);
        var c1 = (ushort)(block[2] | block[3] << 8);
        Span<byte> palette = stackalloc byte[16];
        BuildColorPalette(c0, c1, allowTransparent, palette);
        var indices = (uint)(block[4] | block[5] << 8 | block[6] << 16 | block[7] << 24);

        for (var py = 0; py < 4; py++)
        for (var px = 0; px < 4; px++)
        {
            var x = blockX * 4 + px;
            var y = blockY * 4 + py;
            if (x >= width || y >= height) continue;
            var index = (int)((indices >> (2 * (py * 4 + px))) & 3);
            var dst = checked((int)(((long)y * width + x) * 4));
            output[dst] = palette[index * 4];
            output[dst + 1] = palette[index * 4 + 1];
            output[dst + 2] = palette[index * 4 + 2];
            output[dst + 3] = palette[index * 4 + 3];
        }
    }

    private static void BuildColorPalette(ushort c0, ushort c1, bool allowTransparent, Span<byte> p)
    {
        Decode565(c0, p, 0);
        Decode565(c1, p, 4);
        if (!allowTransparent || c0 > c1)
        {
            for (var c = 0; c < 3; c++)
            {
                p[8 + c] = (byte)((2 * p[c] + p[4 + c]) / 3);
                p[12 + c] = (byte)((p[c] + 2 * p[4 + c]) / 3);
            }
            p[11] = p[15] = 255;
        }
        else
        {
            for (var c = 0; c < 3; c++)
            {
                p[8 + c] = (byte)((p[c] + p[4 + c]) / 2);
                p[12 + c] = 0;
            }
            p[11] = 255;
            p[15] = 0;
        }
        p[3] = p[7] = 255;
    }

    private static void Decode565(ushort value, Span<byte> palette, int offset)
    {
        var r = (value >> 11) & 31;
        var g = (value >> 5) & 63;
        var b = value & 31;
        palette[offset] = (byte)((r * 255 + 15) / 31);
        palette[offset + 1] = (byte)((g * 255 + 31) / 63);
        palette[offset + 2] = (byte)((b * 255 + 15) / 31);
        palette[offset + 3] = 255;
    }

    private static void DecodeDxt3Alpha(ReadOnlySpan<byte> block, int bx, int by, uint width, uint height, Span<byte> output)
    {
        for (var i = 0; i < 16; i++)
        {
            var packed = block[i / 2];
            var alpha = (byte)(((i & 1) == 0 ? packed & 0x0F : packed >> 4) * 17);
            SetAlpha(bx * 4 + i % 4, by * 4 + i / 4, width, height, output, alpha);
        }
    }

    private static void DecodeDxt5Alpha(ReadOnlySpan<byte> block, int bx, int by, uint width, uint height, Span<byte> output)
    {
        Span<byte> table = stackalloc byte[8];
        table[0] = block[0];
        table[1] = block[1];
        if (table[0] > table[1])
        {
            for (var i = 1; i <= 6; i++)
                table[i + 1] = (byte)(((7 - i) * table[0] + i * table[1]) / 7);
        }
        else
        {
            for (var i = 1; i <= 4; i++)
                table[i + 1] = (byte)(((5 - i) * table[0] + i * table[1]) / 5);
            table[6] = 0;
            table[7] = 255;
        }

        ulong indices = 0;
        for (var i = 0; i < 6; i++) indices |= (ulong)block[2 + i] << (8 * i);
        for (var i = 0; i < 16; i++)
        {
            var index = (int)((indices >> (3 * i)) & 7);
            SetAlpha(bx * 4 + i % 4, by * 4 + i / 4, width, height, output, table[index]);
        }
    }

    private static void SetAlpha(int x, int y, uint width, uint height, Span<byte> output, byte alpha)
    {
        if (x >= width || y >= height) return;
        output[checked((int)(((long)y * width + x) * 4 + 3))] = alpha;
    }

    private static void DecodeRgb(ReadOnlySpan<byte> pixels, ReadOnlySpan<byte> header, DdsImageInfo info, Span<byte> output)
    {
        var bits = (int)(info.Format == DdsPixelFormat.Rgb24 ? 24 : 32);
        var bytesPerPixel = bits / 8;
        var redMask = ReadUInt32(header, 92);
        var greenMask = ReadUInt32(header, 96);
        var blueMask = ReadUInt32(header, 100);
        var alphaMask = ReadUInt32(header, 104);
        var hasAlpha = alphaMask != 0;

        for (var y = 0; y < (int)info.Height; y++)
        for (var x = 0; x < (int)info.Width; x++)
        {
            var src = checked(y * info.RowPitch + x * bytesPerPixel);
            uint value = pixels[src] | (uint)pixels[src + 1] << 8;
            if (bytesPerPixel >= 3) value |= (uint)pixels[src + 2] << 16;
            if (bytesPerPixel == 4) value |= (uint)pixels[src + 3] << 24;

            var dst = checked((y * (int)info.Width + x) * 4);
            output[dst] = ExtractChannel(value, blueMask);
            output[dst + 1] = ExtractChannel(value, greenMask);
            output[dst + 2] = ExtractChannel(value, redMask);
            output[dst + 3] = hasAlpha ? ExtractChannel(value, alphaMask) : (byte)255;
        }
    }

    private static byte ExtractChannel(uint value, uint mask)
    {
        if (mask == 0) return 0;
        var shift = System.Numerics.BitOperations.TrailingZeroCount(mask);
        var maximum = mask >> shift;
        var channel = (value & mask) >> shift;
        return (byte)(((ulong)channel * 255 + maximum / 2) / maximum);
    }

    private static uint ReadUInt32(ReadOnlySpan<byte> data, int offset) =>
        System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(offset, 4));
}
