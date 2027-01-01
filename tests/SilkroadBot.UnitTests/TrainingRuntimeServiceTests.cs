using SilkroadBot.Application.Abstractions;
using SilkroadBot.Application.Services;
using SilkroadBot.Application.Training;

namespace SilkroadBot.UnitTests;

public sealed class TrainingRuntimeServiceTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(), "xBot-runtime-tests", Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task EvaluateAsync_UsesProviderTelemetryAndSavedTrainingAreas()
    {
        var areas = new TrainingAreaService(Path.Combine(_directory, "training-areas.json"));
        areas.SaveArea(new TrainingArea
        {
            Name = "Runtime Spot",
            HasCoordinates = true,
            X = 100,
            Y = 100,
            Radius = 40
        });

        var provider = new FakeTelemetryProvider(
            new CharacterTelemetry(true, 25, 110, 100));
        var runtime = new TrainingRuntimeService(provider, areas);

        var decision = await runtime.EvaluateAsync();

        Assert.Equal(TrainingDecisionStatus.InsideSelectedArea, decision.Status);
        Assert.Equal("Runtime Spot", decision.SelectedArea?.Name);
        Assert.True(decision.CanStartTraining);
        Assert.Equal(1, provider.CallCount);
    }

    [Fact]
    public async Task EvaluateAsync_ReturnsWaitingWhenProviderHasNoSnapshot()
    {
        var areas = new TrainingAreaService(Path.Combine(_directory, "training-areas.json"));
        var runtime = new TrainingRuntimeService(
            new FakeTelemetryProvider(null), areas);

        var decision = await runtime.EvaluateAsync();

        Assert.Equal(TrainingDecisionStatus.WaitingForTelemetry, decision.Status);
        Assert.False(decision.CanStartTraining);
    }

    [Fact]
    public async Task EvaluateAsync_PropagatesCancellation()
    {
        var areas = new TrainingAreaService(Path.Combine(_directory, "training-areas.json"));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var runtime = new TrainingRuntimeService(
            new FakeTelemetryProvider(null), areas);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => runtime.EvaluateAsync(cancellation.Token));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, true);
    }

    private sealed class FakeTelemetryProvider(CharacterTelemetry? telemetry)
        : ICharacterTelemetryProvider
    {
        public int CallCount { get; private set; }

        public Task<CharacterTelemetry?> GetLatestAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CallCount++;
            return Task.FromResult(telemetry);
        }
    }
}
