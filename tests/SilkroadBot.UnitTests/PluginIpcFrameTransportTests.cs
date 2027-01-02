using System.Buffers.Binary;
using SilkroadBot.Application.Plugins.Runtime;

namespace SilkroadBot.UnitTests;

public sealed class PluginIpcFrameTransportTests
{
    [Fact]
    public async Task WriteAndReadFrame_RoundTripsPayload()
    {
        var expected = "{\"message\":\"hello\"}"u8.ToArray();
        await using var stream = new MemoryStream();

        await PluginIpcFrameTransport.WriteFrameAsync(stream, expected);
        stream.Position = 0;
        var actual = await PluginIpcFrameTransport.ReadFrameAsync(stream);

        Assert.Equal(expected, actual);
        Assert.Null(await PluginIpcFrameTransport.ReadFrameAsync(stream));
    }

    [Fact]
    public async Task ReadFrame_ReturnsNullForCleanEndOfStream()
    {
        await using var stream = new MemoryStream();

        Assert.Null(await PluginIpcFrameTransport.ReadFrameAsync(stream));
    }

    [Fact]
    public async Task ReadFrame_RejectsPartialHeader()
    {
        await using var stream = new MemoryStream([0, 0]);

        await Assert.ThrowsAsync<EndOfStreamException>(
            async () => { await PluginIpcFrameTransport.ReadFrameAsync(stream); });
    }

    [Fact]
    public async Task ReadFrame_RejectsPartialPayload()
    {
        var bytes = new byte[6];
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(0, 4), 5);
        bytes[4] = 1;
        bytes[5] = 2;
        await using var stream = new MemoryStream(bytes);

        await Assert.ThrowsAsync<EndOfStreamException>(
            async () => await PluginIpcFrameTransport.ReadFrameAsync(stream));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1048577)]
    public async Task ReadFrame_RejectsInvalidFrameLength(int length)
    {
        var header = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(header, length);
        await using var stream = new MemoryStream(header);

        await Assert.ThrowsAsync<InvalidDataException>(
            async () => await PluginIpcFrameTransport.ReadFrameAsync(stream));
    }

    [Fact]
    public async Task WriteFrame_RejectsEmptyAndOversizedPayload()
    {
        await using var stream = new MemoryStream();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            async () => { await PluginIpcFrameTransport.WriteFrameAsync(stream, ReadOnlyMemory<byte>.Empty); });

        var oversized = new byte[PluginIpcEnvelopeCodec.MaximumMessageBytes + 1];
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            async () => { await PluginIpcFrameTransport.WriteFrameAsync(stream, oversized); });
    }

    [Fact]
    public async Task ReadFrame_PropagatesCancellation()
    {
        await using var stream = new BlockingReadStream();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => { await PluginIpcFrameTransport.ReadFrameAsync(stream, cancellation.Token); });
    }

    private sealed class BlockingReadStream : MemoryStream
    {
        public override ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default) =>
            ValueTask.FromCanceled<int>(cancellationToken);
    }
}
