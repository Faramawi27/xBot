using System.Diagnostics;
using SilkroadBot.Application.Plugins;

namespace SilkroadBot.Application.Plugins.Runtime;

/// <summary>
/// Starts one Python interpreter process per plugin. The plugin's stdout is reserved
/// for framed IPC; stderr is drained separately so diagnostics cannot corrupt the protocol.
/// </summary>
public sealed class ProcessPluginWorkerLauncher : IPluginWorkerLauncher
{
    private readonly PluginWorkerLaunchOptions _options;

    public ProcessPluginWorkerLauncher(PluginWorkerLaunchOptions? options = null)
    {
        _options = options ?? new PluginWorkerLaunchOptions();
        if (string.IsNullOrWhiteSpace(_options.PythonExecutablePath))
            throw new ArgumentException("A Python executable path is required.", nameof(options));
        if (_options.GracefulShutdownTimeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(options), "Shutdown timeout must be positive.");
    }

    public ValueTask<IPluginWorkerSession> LaunchAsync(
        PluginDescriptor plugin,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plugin);
        cancellationToken.ThrowIfCancellationRequested();

        var pluginDirectory = Path.GetFullPath(plugin.DirectoryPath);
        var entryPoint = Path.GetFullPath(Path.Combine(pluginDirectory, plugin.Manifest.EntryPoint));
        var relativeEntryPoint = Path.GetRelativePath(pluginDirectory, entryPoint);
        if (Path.IsPathRooted(relativeEntryPoint) ||
            relativeEntryPoint == ".." ||
            relativeEntryPoint.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
            relativeEntryPoint.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal))
            throw new InvalidOperationException("Plugin entry point must remain inside its plugin directory.");

        if (!File.Exists(entryPoint))
            throw new FileNotFoundException("The plugin entry point was not found.", entryPoint);

        var startInfo = new ProcessStartInfo
        {
            FileName = _options.PythonExecutablePath,
            WorkingDirectory = pluginDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.ArgumentList.Add("-u");
        startInfo.ArgumentList.Add(entryPoint);
        startInfo.Environment["XBOT_PLUGIN_ID"] = plugin.Manifest.Id;
        startInfo.Environment["XBOT_PLUGIN_API_VERSION"] = plugin.Manifest.ApiVersion;
        startInfo.Environment["XBOT_PLUGIN_PROTOCOL_VERSION"] =
            PluginIpcEnvelopeCodec.CurrentProtocolVersion.ToString(System.Globalization.CultureInfo.InvariantCulture);

        var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        try
        {
            if (!process.Start())
                throw new InvalidOperationException("Python worker process could not be started.");

            _ = DrainStandardErrorAsync(process.StandardError);
            return ValueTask.FromResult<IPluginWorkerSession>(
                new ProcessPluginWorkerSession(plugin.Manifest.Id, process, _options.GracefulShutdownTimeout));
        }
        catch
        {
            process.Dispose();
            throw;
        }
    }

    private static async Task DrainStandardErrorAsync(StreamReader reader)
    {
        try
        {
            while (await reader.ReadLineAsync().ConfigureAwait(false) is not null)
            {
                // Deliberately drain only. A future diagnostics service can add bounded redacted logging.
            }
        }
        catch (IOException)
        {
            // The worker may exit while stderr is being drained.
        }
        catch (ObjectDisposedException)
        {
            // Session shutdown may dispose the process first.
        }
    }

    private sealed class ProcessPluginWorkerSession(
        string pluginId,
        Process process,
        TimeSpan shutdownTimeout) : IPluginWorkerSession
    {
        private int _disposed;

        public string PluginId { get; } = pluginId;
        public bool HasExited
        {
            get
            {
                try { return process.HasExited; }
                catch (InvalidOperationException) { return true; }
            }
        }

        public Task WaitForExitAsync(CancellationToken cancellationToken = default) =>
            process.WaitForExitAsync(cancellationToken);

        public async ValueTask SendShutdownAsync(CancellationToken cancellationToken = default)
        {
            if (HasExited)
                return;

            using var document = System.Text.Json.JsonDocument.Parse("{}");
            var envelope = new PluginIpcEnvelope(
                PluginIpcEnvelopeCodec.CurrentProtocolVersion,
                PluginIpcMessageType.Shutdown,
                Guid.NewGuid(),
                PluginId,
                document.RootElement.Clone());

            if (!PluginIpcEnvelopeCodec.TryEncode(envelope, out var bytes, out _))
                throw new InvalidOperationException("Could not encode worker shutdown message.");

            await PluginIpcFrameTransport.WriteFrameAsync(
                process.StandardInput.BaseStream,
                bytes,
                cancellationToken).ConfigureAwait(false);
        }

        public void Kill()
        {
            if (!HasExited)
                process.Kill(entireProcessTree: true);
        }

        public async ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
                return;

            if (!HasExited)
            {
                try
                {
                    await SendShutdownAsync().ConfigureAwait(false);
                    using var timeout = new CancellationTokenSource(shutdownTimeout);
                    await WaitForExitAsync(timeout.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    Kill();
                    await WaitForExitAsync().ConfigureAwait(false);
                }
                catch (InvalidOperationException)
                {
                    Kill();
                    await WaitForExitAsync().ConfigureAwait(false);
                }
                catch (IOException)
                {
                    Kill();
                    await WaitForExitAsync().ConfigureAwait(false);
                }
            }

            if (!HasExited)
                Kill();
            process.Dispose();
        }
    }
}
