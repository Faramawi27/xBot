namespace SilkroadBot.Application.Plugins.Runtime;

/// <summary>
/// JSON payload envelope exchanged between xBot and an isolated plugin worker.
/// Payload is opaque to the framing layer and must be validated by the message handler.
/// </summary>
public sealed record PluginIpcEnvelope(
    int ProtocolVersion,
    string MessageType,
    Guid MessageId,
    string PluginId,
    System.Text.Json.JsonElement Payload);
