using System.Text.Json;
using SilkroadBot.Application.Plugins.Runtime;

namespace SilkroadBot.UnitTests;

public sealed class PluginIpcEnvelopeCodecTests
{
    [Fact]
    public void TryEncodeAndDecode_RoundTripsSupportedEnvelope()
    {
        using var document = JsonDocument.Parse("""{"eventName":"character.session.changed"}""");
        var envelope = new PluginIpcEnvelope(
            PluginIpcEnvelopeCodec.CurrentProtocolVersion,
            PluginIpcMessageType.Event,
            Guid.NewGuid(),
            "community.sample-plugin",
            document.RootElement.Clone());

        Assert.True(PluginIpcEnvelopeCodec.TryEncode(envelope, out var bytes, out var encodeError), encodeError);
        Assert.True(PluginIpcEnvelopeCodec.TryDecode(bytes, out var decoded, out var decodeError), decodeError);

        Assert.NotNull(decoded);
        Assert.Equal(envelope.ProtocolVersion, decoded.ProtocolVersion);
        Assert.Equal(envelope.MessageType, decoded.MessageType);
        Assert.Equal(envelope.MessageId, decoded.MessageId);
        Assert.Equal(envelope.PluginId, decoded.PluginId);
        Assert.Equal("character.session.changed", decoded.Payload.GetProperty("eventName").GetString());
    }

    [Fact]
    public void TryDecode_RejectsUnsupportedProtocolVersion()
    {
        var json = "{\"ProtocolVersion\":2,\"MessageType\":\"hello\",\"MessageId\":\"" + Guid.NewGuid() + "\",\"PluginId\":\"sample.plugin\",\"Payload\":{}}";

        Assert.False(PluginIpcEnvelopeCodec.TryDecode(System.Text.Encoding.UTF8.GetBytes(json), out _, out var error));
        Assert.Contains("version", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TryDecode_RejectsUnknownMessageType()
    {
        var json = "{\"ProtocolVersion\":1,\"MessageType\":\"execute-arbitrary\",\"MessageId\":\"" + Guid.NewGuid() + "\",\"PluginId\":\"sample.plugin\",\"Payload\":{}}";

        Assert.False(PluginIpcEnvelopeCodec.TryDecode(System.Text.Encoding.UTF8.GetBytes(json), out _, out var error));
        Assert.Contains("type", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TryDecode_RejectsUnknownFields()
    {
        var json = "{\"ProtocolVersion\":1,\"MessageType\":\"hello\",\"MessageId\":\"" + Guid.NewGuid() + "\",\"PluginId\":\"sample.plugin\",\"Payload\":{},\"Unexpected\":\"value\"}";

        Assert.False(PluginIpcEnvelopeCodec.TryDecode(System.Text.Encoding.UTF8.GetBytes(json), out _, out var error));
        Assert.Contains("JSON", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TryDecode_RejectsInvalidPluginIdAndEmptyMessageId()
    {
        var json = """{"ProtocolVersion":1,"MessageType":"hello","MessageId":"00000000-0000-0000-0000-000000000000","PluginId":" sample.plugin ","Payload":{}}""";

        Assert.False(PluginIpcEnvelopeCodec.TryDecode(System.Text.Encoding.UTF8.GetBytes(json), out _, out var error));
        Assert.Contains("message ID", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TryDecode_RejectsEmptyOversizedAndMalformedMessages()
    {
        Assert.False(PluginIpcEnvelopeCodec.TryDecode([], out _, out _));
        Assert.False(PluginIpcEnvelopeCodec.TryDecode(new byte[PluginIpcEnvelopeCodec.MaximumMessageBytes + 1], out _, out _));
        Assert.False(PluginIpcEnvelopeCodec.TryDecode("{not-json}"u8, out _, out _));
    }

    [Fact]
    public void TryEncode_RejectsOversizedPayload()
    {
        using var document = JsonDocument.Parse("{\"data\":\"" + new string('x', PluginIpcEnvelopeCodec.MaximumMessageBytes) + "\"}");
        var envelope = new PluginIpcEnvelope(
            1,
            PluginIpcMessageType.Request,
            Guid.NewGuid(),
            "sample.plugin",
            document.RootElement.Clone());

        Assert.False(PluginIpcEnvelopeCodec.TryEncode(envelope, out _, out var error));
        Assert.Contains("size", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TryEncode_RejectsPrimitivePayload()
    {
        using var document = JsonDocument.Parse("true");
        var envelope = new PluginIpcEnvelope(
            1,
            PluginIpcMessageType.Request,
            Guid.NewGuid(),
            "sample.plugin",
            document.RootElement.Clone());

        Assert.False(PluginIpcEnvelopeCodec.TryEncode(envelope, out _, out var error));
        Assert.Contains("payload", error, StringComparison.OrdinalIgnoreCase);
    }
}
