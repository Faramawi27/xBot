using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SilkroadBot.Application.Plugins.Runtime;

/// <summary>
/// Bounded JSON codec for one IPC message. Stream framing and worker process management
/// are separate layers; this codec never starts a process or executes plugin code.
/// </summary>
public static class PluginIpcEnvelopeCodec
{
    public const int CurrentProtocolVersion = 1;
    public const int MaximumMessageBytes = 1024 * 1024;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 16
    };

    public static bool TryEncode(PluginIpcEnvelope? envelope, out byte[] bytes, out string error)
    {
        bytes = [];
        if (!TryValidate(envelope, out error))
            return false;

        try
        {
            var encoded = JsonSerializer.SerializeToUtf8Bytes(envelope, SerializerOptions);
            if (encoded.Length > MaximumMessageBytes)
            {
                error = "IPC message exceeds the maximum allowed size.";
                return false;
            }

            bytes = encoded;
            error = string.Empty;
            return true;
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            error = "IPC message could not be serialized.";
            return false;
        }
    }

    public static bool TryDecode(ReadOnlySpan<byte> bytes, out PluginIpcEnvelope? envelope, out string error)
    {
        envelope = null;
        if (bytes.IsEmpty || bytes.Length > MaximumMessageBytes)
        {
            error = "IPC message size is invalid.";
            return false;
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<PluginIpcEnvelope>(bytes, SerializerOptions);
            if (!TryValidate(parsed, out error))
                return false;

            envelope = parsed;
            error = string.Empty;
            return true;
        }
        catch (JsonException)
        {
            error = "IPC message is not valid protocol JSON.";
            return false;
        }
    }

    private static bool TryValidate(PluginIpcEnvelope? envelope, out string error)
    {
        if (envelope is null)
        {
            error = "IPC message is required.";
            return false;
        }

        if (envelope.ProtocolVersion != CurrentProtocolVersion)
        {
            error = "IPC protocol version is not supported.";
            return false;
        }

        if (!PluginIpcMessageType.IsSupported(envelope.MessageType))
        {
            error = "IPC message type is not supported.";
            return false;
        }

        if (envelope.MessageId == Guid.Empty)
        {
            error = "IPC message ID is required.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(envelope.PluginId) ||
            !string.Equals(envelope.PluginId, envelope.PluginId.Trim(), StringComparison.Ordinal) ||
            envelope.PluginId.Length > 64)
        {
            error = "IPC plugin ID is invalid.";
            return false;
        }

        if (envelope.Payload.ValueKind is not (JsonValueKind.Object or JsonValueKind.Array or JsonValueKind.Null))
        {
            error = "IPC payload must be a JSON object, array, or null.";
            return false;
        }

        error = string.Empty;
        return true;
    }
}
