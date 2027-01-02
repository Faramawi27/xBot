namespace SilkroadBot.Application.Plugins.Runtime;

public sealed record PluginWorkerLaunchOptions
{
    public string PythonExecutablePath { get; init; } =
        Environment.GetEnvironmentVariable("XBOT_PYTHON_EXECUTABLE") ?? "python";

    public TimeSpan StartupTimeout { get; init; } = TimeSpan.FromSeconds(5);

    public TimeSpan GracefulShutdownTimeout { get; init; } = TimeSpan.FromSeconds(3);
}
