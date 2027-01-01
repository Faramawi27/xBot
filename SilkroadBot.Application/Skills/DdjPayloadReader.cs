using System.Buffers.Binary;

namespace SilkroadBot.Application.Skills;

/// <summary>
/// Extracts and validates the DDS payload wrapped by a Silkroad DDJ file.
/// This does not decode pixels or access a PK2 archive.
/// </summary>
public static class DdjPayloadReader
{
    public const int JoyMaxHeaderLength = 20;
    public const int DdsHeaderLength = 128;
    public const int MaximumDimension = 4096;
    public const long MaximumPixelCount = 16_777_216;

    private static ReadOnlySpan<byte> DdsMagic => "DDS "u8;

    public static bool TryExtractDds(
        ReadOnlySpan<byte> ddjBytes,
        out byte[] ddsBytes,
        out string error)
    {
        ddsBytes = [];
        error = string.Empty;

        if (ddjBytes.Length < JoyMaxHeaderLength + DdsHeaderLength)
        {
            error = "The DDJ file is too small to contain a complete DDS header.";
            return false;
        }

        var dds = ddjBytes[JoyMaxHeaderLength..];

        if (!dds[..4].SequenceEqual(DdsMagic))
        {
            error = "The DDJ payload does not contain a DDS signature.";
            return false;
        }

        var headerSize = BinaryPrimitives.ReadUInt32LittleEndian(dds.Slice(4, 4));
        var height = BinaryPrimitives.ReadUInt32LittleEndian(dds.Slice(12, 4));
        var width = BinaryPrimitives.ReadUInt32LittleEndian(dds.Slice(16, 4));
        var pixelFormatSize = BinaryPrimitives.ReadUInt32LittleEndian(dds.Slice(76, 4));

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

        if (!DdsHeaderReader.TryReadInfo(dds, out _, out error))
            return false;

        ddsBytes = dds.ToArray();
        return true;
    }
}
