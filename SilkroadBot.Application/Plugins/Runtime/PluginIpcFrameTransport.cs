using System.Buffers.Binary;

namespace SilkroadBot.Application.Plugins.Runtime;

/// <summary>
/// Length-prefixed IPC stream framing. The 4-byte big-endian prefix contains
/// the UTF-8 JSON envelope byte count; envelope validation is handled by the codec.
/// </summary>
public static class PluginIpcFrameTransport
{
    private const int HeaderLength = sizeof(int);

    public static async ValueTask<byte[]?> ReadFrameAsync(
        Stream stream,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanRead)
            throw new ArgumentException("The IPC stream must be readable.", nameof(stream));

        var header = new byte[HeaderLength];
        var headerBytesRead = await ReadAtMostAsync(stream, header, cancellationToken).ConfigureAwait(false);
        if (headerBytesRead == 0)
            return null;
        if (headerBytesRead != HeaderLength)
            throw new EndOfStreamException("IPC frame header ended unexpectedly.");

        var frameLength = BinaryPrimitives.ReadInt32BigEndian(header);
        if (frameLength <= 0 || frameLength > PluginIpcEnvelopeCodec.MaximumMessageBytes)
            throw new InvalidDataException("IPC frame length is outside the allowed range.");

        var payload = new byte[frameLength];
        var payloadBytesRead = await ReadAtMostAsync(stream, payload, cancellationToken).ConfigureAwait(false);
        if (payloadBytesRead != frameLength)
            throw new EndOfStreamException("IPC frame payload ended unexpectedly.");

        return payload;
    }

    public static async ValueTask WriteFrameAsync(
        Stream stream,
        ReadOnlyMemory<byte> payload,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanWrite)
            throw new ArgumentException("The IPC stream must be writable.", nameof(stream));
        if (payload.IsEmpty || payload.Length > PluginIpcEnvelopeCodec.MaximumMessageBytes)
            throw new ArgumentOutOfRangeException(nameof(payload), "IPC frame length is outside the allowed range.");

        var header = new byte[HeaderLength];
        BinaryPrimitives.WriteInt32BigEndian(header, payload.Length);
        await stream.WriteAsync(header, cancellationToken).ConfigureAwait(false);
        await stream.WriteAsync(payload, cancellationToken).ConfigureAwait(false);
        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async ValueTask<int> ReadAtMostAsync(
        Stream stream,
        Memory<byte> buffer,
        CancellationToken cancellationToken)
    {
        var total = 0;
        while (total < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer[total..], cancellationToken).ConfigureAwait(false);
            if (read == 0)
                break;
            total += read;
        }

        return total;
    }
}
