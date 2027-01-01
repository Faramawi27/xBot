using System.Buffers.Binary;

namespace SilkroadBot.Application.Skills;

public enum DdsPixelFormat
{
    Dxt1,
    Dxt3,
    Dxt5,
    Rgb24,
    Rgba32
}

public readonly record struct DdsImageInfo(
    uint Width,
    uint Height,
    DdsPixelFormat Format,
    int DataOffset,
    int RequiredDataLength,
    int RowPitch);

/// <summary>
/// Validates common legacy DDS headers and computes their bounded pixel-data layout.
/// This class does not decode pixels.
/// </summary>
public static class DdsHeaderReader
{
    public const int HeaderLength = 128;
    public const uint MaximumDimension = 4096;
    public const long MaximumPixelCount = 16_777_216;
    public const int MaximumDataLength = 64 * 1024 * 1024;

    private const uint PixelFormatFourCc = 0x4;
    private const uint PixelFormatRgb = 0x40;
    private const uint PixelFormatAlphaPixels = 0x1;
    private const uint DdsdPitch = 0x8;

    public static bool TryReadInfo(
        ReadOnlySpan<byte> dds,
        out DdsImageInfo info,
        out string error)
    {
        info = default;
        error = string.Empty;

        if (dds.Length < HeaderLength)
        {
            error = "The DDS data is too small to contain a complete header.";
            return false;
        }

        if (!dds[..4].SequenceEqual("DDS "u8))
        {
            error = "The DDS signature is invalid.";
            return false;
        }

        var headerSize = BinaryPrimitives.ReadUInt32LittleEndian(dds.Slice(4, 4));
        var flags = BinaryPrimitives.ReadUInt32LittleEndian(dds.Slice(8, 4));
        var height = BinaryPrimitives.ReadUInt32LittleEndian(dds.Slice(12, 4));
        var width = BinaryPrimitives.ReadUInt32LittleEndian(dds.Slice(16, 4));
        var pitchOrLinearSize = BinaryPrimitives.ReadUInt32LittleEndian(dds.Slice(20, 4));
        var pixelFormatSize = BinaryPrimitives.ReadUInt32LittleEndian(dds.Slice(76, 4));
        var pixelFormatFlags = BinaryPrimitives.ReadUInt32LittleEndian(dds.Slice(80, 4));

        if (headerSize != 124 || pixelFormatSize != 32)
        {
            error = "The DDS header contains invalid structure sizes.";
            return false;
        }

        if (width == 0 || height == 0 ||
            width > MaximumDimension || height > MaximumDimension ||
            (long)width * height > MaximumPixelCount)
        {
            error = "The DDS dimensions are invalid or exceed the supported limits.";
            return false;
        }

        if ((pixelFormatFlags & PixelFormatFourCc) != 0)
        {
            var fourCc = BinaryPrimitives.ReadUInt32LittleEndian(dds.Slice(84, 4));
            var format = fourCc switch
            {
                0x31545844 => DdsPixelFormat.Dxt1, // DXT1
                0x33545844 => DdsPixelFormat.Dxt3, // DXT3
                0x35545844 => DdsPixelFormat.Dxt5, // DXT5
                _ => (DdsPixelFormat?)null
            };

            if (format is null)
            {
                error = "The DDS FourCC compression format is not supported.";
                return false;
            }

            var blockBytes = format == DdsPixelFormat.Dxt1 ? 8L : 16L;
            var blocksWide = Math.Max(1L, ((long)width + 3) / 4);
            var blocksHigh = Math.Max(1L, ((long)height + 3) / 4);
            var required = blocksWide * blocksHigh * blockBytes;
            if (!TryValidateDataLength(dds.Length - HeaderLength, required, out var requiredLength, out error))
                return false;

            info = new DdsImageInfo(width, height, format.Value, HeaderLength, requiredLength, 0);
            return true;
        }

        if ((pixelFormatFlags & PixelFormatRgb) == 0)
        {
            error = "The DDS pixel format is not a supported RGB or DXT format.";
            return false;
        }

        var bitsPerPixel = BinaryPrimitives.ReadUInt32LittleEndian(dds.Slice(88, 4));
        if (bitsPerPixel is not (24 or 32))
        {
            error = "Only 24-bit and 32-bit uncompressed DDS pixels are supported.";
            return false;
        }

        var redMask = BinaryPrimitives.ReadUInt32LittleEndian(dds.Slice(92, 4));
        var greenMask = BinaryPrimitives.ReadUInt32LittleEndian(dds.Slice(96, 4));
        var blueMask = BinaryPrimitives.ReadUInt32LittleEndian(dds.Slice(100, 4));
        var alphaMask = BinaryPrimitives.ReadUInt32LittleEndian(dds.Slice(104, 4));
        var validMask = bitsPerPixel == 24 ? 0x00FF_FFFFu : uint.MaxValue;

        if (redMask == 0 || greenMask == 0 || blueMask == 0 ||
            (redMask | greenMask | blueMask | alphaMask) > validMask ||
            (redMask & greenMask) != 0 || (redMask & blueMask) != 0 ||
            (greenMask & blueMask) != 0 ||
            !IsContiguousMask(redMask) || !IsContiguousMask(greenMask) ||
            !IsContiguousMask(blueMask) || (alphaMask != 0 && !IsContiguousMask(alphaMask)) ||
            (alphaMask & (redMask | greenMask | blueMask)) != 0 ||
            (bitsPerPixel == 24 && alphaMask != 0))
        {
            error = "The DDS RGB channel masks are invalid or overlapping.";
            return false;
        }

        if (bitsPerPixel == 32 &&
            (pixelFormatFlags & PixelFormatAlphaPixels) != 0 &&
            alphaMask == 0)
        {
            error = "The DDS alpha channel is declared but has no channel mask.";
            return false;
        }

        var minimumPitch = checked((long)width * (bitsPerPixel / 8));
        var rowPitch = minimumPitch;
        if ((flags & DdsdPitch) != 0)
        {
            if (pitchOrLinearSize < minimumPitch || pitchOrLinearSize > MaximumDataLength)
            {
                error = "The DDS row pitch is invalid or exceeds the supported limit.";
                return false;
            }

            rowPitch = pitchOrLinearSize;
        }

        var requiredBytes = rowPitch * height;
        if (!TryValidateDataLength(dds.Length - HeaderLength, requiredBytes, out var dataLength, out error))
            return false;

        var pixelFormat = bitsPerPixel == 24 ? DdsPixelFormat.Rgb24 : DdsPixelFormat.Rgba32;
        info = new DdsImageInfo(width, height, pixelFormat, HeaderLength, dataLength, checked((int)rowPitch));
        return true;
    }

    private static bool IsContiguousMask(uint mask)
    {
        if (mask == 0) return false;
        var normalized = mask >> System.Numerics.BitOperations.TrailingZeroCount(mask);
        return (normalized & (normalized + 1)) == 0;
    }

    private static bool TryValidateDataLength(
        int available,
        long required,
        out int requiredLength,
        out string error)
    {
        requiredLength = 0;
        error = string.Empty;

        if (required <= 0 || required > MaximumDataLength || required > int.MaxValue)
        {
            error = "The DDS pixel data exceeds the supported size limit.";
            return false;
        }

        if (available < required)
        {
            error = "The DDS pixel data is truncated.";
            return false;
        }

        requiredLength = (int)required;
        return true;
    }
}
