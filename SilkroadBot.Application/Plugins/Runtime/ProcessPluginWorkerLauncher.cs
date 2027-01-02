using System.Diagnostics;
using SilkroadBot.Application.Plugins;
using SilkroadBot.Application.Plugins.Events;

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
        if (_options.StartupTimeout <= TimeSpan.Zero || _options.GracefulShutdownTimeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(options), "Worker startup and shutdown timeouts must be positive.");
    }

    public async ValueTask<IPluginWorkerSession> LaunchAsync(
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
        var sdkDirectory = Path.Combine(AppContext.BaseDirectory, "python");
        var existingPythonPath = startInfo.Environment.TryGetValue("PYTHONPATH", out var pythonPath)
            ? pythonPath
            : Environment.GetEnvironmentVariable("PYTHONPATH");
        startInfo.Environment["PYTHONPATH"] = string.IsNullOrEmpty(existingPythonPath)
            ? sdkDirectory
            : sdkDirectory + Path.PathSeparator + existingPythonPath;

        var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        try
        {
            if (!process.Start())
                throw new InvalidOperationException("Python worker process could not be started.");

            _ = DrainStandardErrorAsync(process.StandardError);
            using var startupTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            startupTimeout.CancelAfter(_options.StartupTimeout);
            var readyFrame = await PluginIpcFrameTransport.ReadFrameAsync(
                process.StandardOutput.BaseStream,
                startupTimeout.Token).ConfigureAwait(false);
            if (readyFrame is null ||
                !PluginIpcEnvelopeCodec.TryDecode(readyFrame, out var ready, out _) ||
                ready is null ||
                ready.MessageType != PluginIpcMessageType.Ready ||
                !string.Equals(ready.PluginId, plugin.Manifest.Id, StringComparison.Ordinal))
                throw new InvalidDataException("Python worker did not complete a valid ready handshake.");

            return new ProcessPluginWorkerSession(plugin.Manifest.Id, process, _options.GracefulShutdownTimeout);
        }
        catch
        {
            try
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync().ConfigureAwait(false);
            }
            catch (InvalidOperationException)
            {
                // Process startup may have failed before a process handle was created.
            }
            catch (System.ComponentModel.Win32Exception)
            {
                // Best-effort cleanup after a failed worker launch.
            }
            finally
            {
                process.Dispose();
            }
            throw;
        }
    }

    private static async Task DrainStandardErrorAsync(StreamReader reader)
    {
        try
        {
            var buffer = new char[4096];
            while (await reader.ReadAsync(buffer.AsMemory()).ConfigureAwait(false) > 0)
            {
                // Deliberately drain in fixed-size chunks. A future diagnostics service can add bounded redacted logging.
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
        private readonly SemaphoreSlim _writeLock = new(1, 1);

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

        public async ValueTask SendEventAsync(
            PluginEvent pluginEvent,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(pluginEvent);
            if (pluginEvent is not (CharacterSessionChangedEvent or CharacterSkillsChangedEvent))
                throw new NotSupportedException("The plugin event is not supported by the worker IPC contract.");

            var payload = System.Text.Json.JsonSerializer.SerializeToElement(new
            {
                eventId = pluginEvent.EventId,
                eventName = pluginEvent.EventName,
                contractVersion = pluginEvent.ContractVersion,
                sessionId = pluginEvent.SessionId,
                occurredAt = pluginEvent.OccurredAt,
                data = System.Text.Json.JsonSerializer.SerializeToElement(pluginEvent, pluginEvent.GetType())
            });
            var envelope = new PluginIpcEnvelope(
                PluginIpcEnvelopeCodec.CurrentProtocolVersion,
                PluginIpcMessageType.Event,
                Guid.NewGuid(),
                PluginId,
                payload);

            if (!PluginIpcEnvelopeCodec.TryEncode(envelope, out var bytes, out _))
                throw new InvalidOperationException("Could not encode plugin event message.");

            await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                if (HasExited)
                    throw new InvalidOperationException("The plugin worker has exited.");
                await PluginIpcFrameTransport.WriteFrameAsync(
                    process.StandardInput.BaseStream,
                    bytes,
                    cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                _writeLock.Release();
            }
        }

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

            await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                await PluginIpcFrameTransport.WriteFrameAsync(
                    process.StandardInput.BaseStream,
                    bytes,
                    cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                _writeLock.Release();
            }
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
            _writeLock.Dispose();
        }
    }
}
