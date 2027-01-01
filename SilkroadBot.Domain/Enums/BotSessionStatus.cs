
namespace SilkroadBot.Domain.Enums;

public enum BotSessionStatus
{
    Stopped = 0,
    Starting = 1,
    Connecting = 2,
    Connected = 3,
    Running = 4,
    Paused = 5,
    Reconnecting = 6,
    Stopping = 7,
    Error = 8
}
