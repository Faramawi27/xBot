namespace SilkroadBot.Application.Plugins.Events;

/// <summary>Aggregate outcome for one event dispatch.</summary>
public sealed record PluginEventDispatchResult(
    Guid EventId,
    int DeliveredCount,
    int FailedCount,
    int SkippedPermissionCount,
    IReadOnlyList<PluginEventHandlerFailure> Failures);

/// <summary>Safe failure details; exception messages and stack traces are not exposed.</summary>
public sealed record PluginEventHandlerFailure(
    string PluginId,
    string EventName,
    string ErrorCode);
