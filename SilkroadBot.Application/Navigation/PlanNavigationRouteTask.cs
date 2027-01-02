using SilkroadBot.Application.Tasks;
using SilkroadBot.Domain.Navigation;

namespace SilkroadBot.Application.Navigation;

/// <summary>
/// Plans a route and publishes it for the current verified session. It does not
/// send movement commands or claim that the route is traversable in the game.
/// </summary>
public sealed class PlanNavigationRouteTask : IBotTask
{
    private readonly NavigationGraph graph;
    private readonly string startNodeId;
    private readonly string destinationNodeId;
    private readonly NavigationPlanStateStore stateStore;

    public PlanNavigationRouteTask(
        string id,
        NavigationGraph graph,
        string startNodeId,
        string destinationNodeId,
        NavigationPlanStateStore stateStore)
    {
        if (string.IsNullOrWhiteSpace(id) || id.Length > 128)
            throw new ArgumentException("Task ID must contain 1 to 128 characters.", nameof(id));
        this.graph = graph ?? throw new ArgumentNullException(nameof(graph));
        this.startNodeId = startNodeId ?? throw new ArgumentNullException(nameof(startNodeId));
        this.destinationNodeId = destinationNodeId ?? throw new ArgumentNullException(nameof(destinationNodeId));
        this.stateStore = stateStore ?? throw new ArgumentNullException(nameof(stateStore));
        Id = id.Trim();
    }

    public string Id { get; }

    public Task ExecuteAsync(
        BotTaskContext context,
        IProgress<BotTaskProgress> progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(progress);
        if (context.SessionId == Guid.Empty)
            throw new ArgumentException("A verified process session is required.", nameof(context));

        cancellationToken.ThrowIfCancellationRequested();
        progress.Report(new BotTaskProgress(10, "RoutePlanning", "Calculating a route."));
        var route = NavigationRoutePlanner.FindRoute(graph, startNodeId, destinationNodeId);
        cancellationToken.ThrowIfCancellationRequested();

        var message = route.Status switch
        {
            NavigationRouteStatus.Found => "Route planned. No movement command was sent.",
            NavigationRouteStatus.Unreachable => "No route exists in the supplied navigation graph.",
            _ => "The start or destination node is invalid."
        };

        stateStore.Publish(new NavigationPlanSnapshot(
            context.SessionId,
            Id,
            route.Status,
            route.NodeIds,
            route.TotalCost,
            message,
            DateTimeOffset.UtcNow));

        progress.Report(new BotTaskProgress(100, "RoutePlanning", message));
        return Task.CompletedTask;
    }
}
