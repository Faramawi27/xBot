using System.Windows.Media;
using System.Windows.Media.Imaging;
using SilkroadBot.Application.Skills;

namespace SilkroadBot.Skills;

/// <summary>
/// Converts validated DDS/DDJ data into a frozen WPF bitmap.
/// This adapter keeps WPF dependencies out of the application layer.
/// </summary>
public static class DdsBitmapSourceFactory
{
    public static bool TryCreate(
        ReadOnlySpan<byte> dds,
        out BitmapSource? bitmap,
        out string error)
    {
        bitmap = null;

        if (!DdsPixelDecoder.TryDecode(dds, out var decoded, out error))
            return false;

        try
        {
            var stride = checked((int)decoded.Width * 4);
            var source = BitmapSource.Create(
                checked((int)decoded.Width),
                checked((int)decoded.Height),
                96,
                96,
                PixelFormats.Bgra32,
                palette: null,
                pixels: decoded.Bgra32,
                stride);

            source.Freeze();
            bitmap = source;
            error = string.Empty;
            return true;
        }
        catch (Exception ex) when (
            ex is ArgumentException ||
            ex is InvalidOperationException ||
            ex is OverflowException)
        {
            error = $"The decoded DDS image could not be converted to a WPF bitmap: {ex.Message}";
            return false;
        }
    }
}
