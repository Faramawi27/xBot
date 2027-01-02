namespace SilkroadBot.Application.Plugins.Runtime;

public enum PluginWorkerState
{
    Starting,
    ProcessStarted,
    Ready,
    Stopping,
    Stopped,
    Failed
}
