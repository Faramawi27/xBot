namespace SilkroadBot.Application.Plugins.Runtime;

/// <summary>Stable message kinds for the versioned host/worker IPC protocol.</summary>
public static class PluginIpcMessageType
{
    public const string Hello = "hello";
    public const string Ready = "ready";
    public const string Event = "event";
    public const string Request = "request";
    public const string Response = "response";
    public const string Error = "error";
    public const string Shutdown = "shutdown";

    public static bool IsSupported(string? value) => value is
        Hello or Ready or Event or Request or Response or Error or Shutdown;
}
