namespace SilkroadBot.Application.Tasks;

/// <summary>
/// Executes a fixed sequence of task steps in order. A failed or cancelled step
/// stops the sequence; no automatic retries are performed.
/// </summary>
public sealed class SequentialBotTask : IBotTask
{
    private readonly IReadOnlyList<IBotTask> steps;

    public SequentialBotTask(string id, IEnumerable<IBotTask> steps)
    {
        if (string.IsNullOrWhiteSpace(id) || id.Length > 128)
            throw new ArgumentException("Task ID must contain 1 to 128 characters.", nameof(id));
        ArgumentNullException.ThrowIfNull(steps);

        var materialized = steps.ToArray();
        if (materialized.Length is < 1 or > 64)
            throw new ArgumentOutOfRangeException(nameof(steps), "A sequence must contain between 1 and 64 steps.");
        if (materialized.Any(step => step is null || string.IsNullOrWhiteSpace(step.Id)))
            throw new ArgumentException("Every sequence step must have a valid task ID.", nameof(steps));

        Id = id.Trim();
        this.steps = Array.AsReadOnly(materialized);
    }

    public string Id { get; }

    public async Task ExecuteAsync(
        BotTaskContext context,
        IProgress<BotTaskProgress> progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(progress);

        for (var index = 0; index < steps.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var step = steps[index];
            var stepStart = index * 100 / steps.Count;
            var stepEnd = (index + 1) * 100 / steps.Count;

            progress.Report(new BotTaskProgress(stepStart, step.Id, $"Starting step {index + 1} of {steps.Count}."));
            var mappedProgress = new StepProgress(progress, step.Id, stepStart, stepEnd - stepStart);
            await step.ExecuteAsync(context, mappedProgress, cancellationToken).ConfigureAwait(false);
            progress.Report(new BotTaskProgress(stepEnd, step.Id, $"Completed step {index + 1} of {steps.Count}."));
        }
    }

    private sealed class StepProgress(
        IProgress<BotTaskProgress> outer,
        string stage,
        int start,
        int width) : IProgress<BotTaskProgress>
    {
        public void Report(BotTaskProgress value)
        {
            var percentage = Math.Clamp(value.Percentage, 0, 100);
            outer.Report(new BotTaskProgress(start + percentage * width / 100,
                string.IsNullOrWhiteSpace(value.Stage) ? stage : $"{stage}: {value.Stage}",
                value.Message ?? string.Empty));
        }
    }
}
