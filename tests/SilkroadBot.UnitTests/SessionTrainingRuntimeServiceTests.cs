using SilkroadBot.Application.Services;
using SilkroadBot.Application.Training;

namespace SilkroadBot.UnitTests;

public sealed class SessionTrainingRuntimeServiceTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "xbot-session-training", Guid.NewGuid().ToString("N"));

    [Fact]
    public void Evaluate_UsesOnlyTheRequestedSessionSnapshot()
    {
        var areas = new TrainingAreaService(Path.Combine(directory, "areas.json"));
        areas.SaveArea(new TrainingArea { Name = "Spot", HasCoordinates = true, X = 100, Y = 100, Radius = 25 });
        var store = new CharacterTrainingTelemetryStateStore();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        store.Publish(first, Snapshot(20, 100, 100));
        store.Publish(second, Snapshot(20, 900, 900));
        var service = new SessionTrainingRuntimeService(store, areas);

        var decision = service.Evaluate(first);

        Assert.Equal(TrainingDecisionStatus.InsideSelectedArea, decision.Status);
        Assert.Equal("Spot", decision.SelectedArea?.Name);
    }

    [Fact]
    public void Evaluate_ReturnsWaitingWhenSessionHasNoObservedTelemetry()
    {
        var service = new SessionTrainingRuntimeService(
            new CharacterTrainingTelemetryStateStore(),
            new TrainingAreaService(Path.Combine(directory, "areas.json")));

        Assert.Equal(TrainingDecisionStatus.WaitingForTelemetry, service.Evaluate(Guid.NewGuid()).Status);
        Assert.Equal(TrainingDecisionStatus.WaitingForTelemetry, service.Evaluate(Guid.Empty).Status);
    }

    private static CharacterTrainingTelemetrySnapshot Snapshot(int level, int x, int y) =>
        new(new CharacterTelemetry(true, level, x, y), DateTimeOffset.UtcNow);

    public void Dispose()
    {
        if (Directory.Exists(directory)) Directory.Delete(directory, true);
    }
}
