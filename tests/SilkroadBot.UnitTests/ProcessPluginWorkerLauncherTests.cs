using SilkroadBot.Application.Plugins;
using SilkroadBot.Application.Plugins.Runtime;

namespace SilkroadBot.UnitTests;

public sealed class ProcessPluginWorkerLauncherTests
{
    [Fact]
    public async Task LaunchAsync_RejectsEntryPointOutsidePluginDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var launcher = new ProcessPluginWorkerLauncher(
                new PluginWorkerLaunchOptions { PythonExecutablePath = "python-that-must-not-be-started" });

            await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            {
                await launcher.LaunchAsync(CreatePlugin(directory, "../outside.py"));
            });
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task LaunchAsync_RejectsMissingEntryPoint()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var launcher = new ProcessPluginWorkerLauncher(
                new PluginWorkerLaunchOptions { PythonExecutablePath = "python-that-must-not-be-started" });

            await Assert.ThrowsAsync<FileNotFoundException>(async () =>
            {
                await launcher.LaunchAsync(CreatePlugin(directory, "main.py"));
            });
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Constructor_RejectsInvalidTimeouts()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ProcessPluginWorkerLauncher(new PluginWorkerLaunchOptions
            {
                StartupTimeout = TimeSpan.Zero
            }));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ProcessPluginWorkerLauncher(new PluginWorkerLaunchOptions
            {
                GracefulShutdownTimeout = TimeSpan.Zero
            }));
    }

    private static PluginDescriptor CreatePlugin(string directory, string entryPoint) =>
        new(
            directory,
            new PluginManifest(
                "sample.plugin",
                "Sample Plugin",
                "1.0.0",
                "1.0",
                entryPoint,
                []),
            []);
}
