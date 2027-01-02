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

    private sealed class ProcessPluginWorkerSession : IPluginWorkerSession
    {
        private readonly Process process;
        private readonly TimeSpan shutdownTimeout;
        private int _disposed;
        private readonly SemaphoreSlim _writeLock = new(1, 1);
        private Func<PluginIpcEnvelope, CancellationToken, ValueTask<PluginIpcEnvelope>>? _requestHandler;
        private readonly CancellationTokenSource _readerCancellation = new();
        private readonly Task _readerTask;

        public ProcessPluginWorkerSession(string pluginId, Process process, TimeSpan shutdownTimeout)
        {
            PluginId = pluginId;
            this.process = process;
            this.shutdownTimeout = shutdownTimeout;
            _readerTask = Task.Run(ReadWorkerMessagesAsync);
        }

        public string PluginId { get; }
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

        public void SetRequestHandler(Func<PluginIpcEnvelope, CancellationToken, ValueTask<PluginIpcEnvelope>> handler)
        {
            ArgumentNullException.ThrowIfNull(handler);
            if (Interlocked.CompareExchange(ref _requestHandler, handler, null) is not null)
                throw new InvalidOperationException("A worker request handler is already registered.");
        }

        private async Task ReadWorkerMessagesAsync()
        {
            try
            {
                while (!_readerCancellation.IsCancellationRequested)
                {
                    var frame = await PluginIpcFrameTransport.ReadFrameAsync(
                        process.StandardOutput.BaseStream, _readerCancellation.Token).ConfigureAwait(false);
                    if (frame is null)
                        return;
                    if (!PluginIpcEnvelopeCodec.TryDecode(frame, out var message, out _) || message is null ||
                        message.MessageType != PluginIpcMessageType.Request ||
                        !string.Equals(message.PluginId, PluginId, StringComparison.Ordinal))
                    {
                        Kill();
                        return;
                    }

                    var handler = Volatile.Read(ref _requestHandler);
                    if (handler is null)
                    {
                        await SendErrorAsync(message, "BROKER_UNAVAILABLE", "The host capability broker is unavailable.").ConfigureAwait(false);
                        continue;
                    }

                    PluginIpcEnvelope response;
                    try
                    {
                        response = await handler(message, _readerCancellation.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) when (_readerCancellation.IsCancellationRequested)
                    {
                        return;
                    }
                    catch
                    {
                        await SendErrorAsync(message, "REQUEST_FAILED", "The host could not complete the capability request.").ConfigureAwait(false);
                        continue;
                    }

                    await WriteEnvelopeAsync(response, _readerCancellation.Token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (_readerCancellation.IsCancellationRequested) { }
            catch (IOException) { }
            catch (InvalidDataException) { Kill(); }
            catch (ObjectDisposedException) { }
        }

        private ValueTask SendErrorAsync(PluginIpcEnvelope request, string code, string message) =>
            WriteEnvelopeAsync(new PluginIpcEnvelope(
                PluginIpcEnvelopeCodec.CurrentProtocolVersion,
                PluginIpcMessageType.Error,
                request.MessageId,
                PluginId,
                System.Text.Json.JsonSerializer.SerializeToElement(new { ok = false, error = new { code, message } })),
                _readerCancellation.Token);

        private async ValueTask WriteEnvelopeAsync(PluginIpcEnvelope envelope, CancellationToken cancellationToken)
        {
            if (!PluginIpcEnvelopeCodec.TryEncode(envelope, out var bytes, out _))
                throw new InvalidOperationException("Could not encode worker response message.");
            await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                if (HasExited)
                    return;
                await PluginIpcFrameTransport.WriteFrameAsync(process.StandardInput.BaseStream, bytes, cancellationToken).ConfigureAwait(false);
            }
            finally { _writeLock.Release(); }
        }

        public async ValueTask SendEventAsync(
            PluginEvent pluginEvent,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(pluginEvent);
            if (pluginEvent is not (CharacterSessionChangedEvent or CharacterSkillsChangedEvent or InventoryChangedEvent or PartyChangedEvent or PetsChangedEvent))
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


        public async ValueTask SendUiActionAsync(
            string actionId,
            CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(actionId);
            if (actionId.Length > 64 ||
                !actionId.All(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '_' or '-'))
                throw new ArgumentException("Plugin UI action ID is invalid.", nameof(actionId));

            var payload = System.Text.Json.JsonSerializer.SerializeToElement(new
            {
                eventId = Guid.NewGuid(),
                eventName = "plugin.ui.action",
                contractVersion = 1,
                actionId,
                occurredAt = DateTimeOffset.UtcNow
            });
            var envelope = new PluginIpcEnvelope(
                PluginIpcEnvelopeCodec.CurrentProtocolVersion,
                PluginIpcMessageType.Event,
                Guid.NewGuid(),
                PluginId,
                payload);
            if (!PluginIpcEnvelopeCodec.TryEncode(envelope, out var bytes, out _))
                throw new InvalidOperationException("Could not encode plugin UI action.");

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

        public async ValueTask SendUiControlChangedAsync(
            string controlId,
            string value,
            CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(controlId);
            ArgumentNullException.ThrowIfNull(value);
            if (controlId.Length > 64 || value.Length > 500 ||
                !controlId.All(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '_' or '-'))
                throw new ArgumentException("Plugin UI control value is invalid.");

            var payload = System.Text.Json.JsonSerializer.SerializeToElement(new
            {
                eventId = Guid.NewGuid(),
                eventName = "plugin.ui.control.changed",
                contractVersion = 1,
                controlId,
                value,
                occurredAt = DateTimeOffset.UtcNow
            });
            var envelope = new PluginIpcEnvelope(
                PluginIpcEnvelopeCodec.CurrentProtocolVersion,
                PluginIpcMessageType.Event,
                Guid.NewGuid(),
                PluginId,
                payload);
            if (!PluginIpcEnvelopeCodec.TryEncode(envelope, out var bytes, out _))
                throw new InvalidOperationException("Could not encode plugin UI control event.");

            await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                if (HasExited)
                    throw new InvalidOperationException("The plugin worker has exited.");
                await PluginIpcFrameTransport.WriteFrameAsync(
                    process.StandardInput.BaseStream, bytes, cancellationToken).ConfigureAwait(false);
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
            _readerCancellation.Cancel();
            try { await _readerTask.ConfigureAwait(false); }
            catch (OperationCanceledException) { }
            process.Dispose();
            _readerCancellation.Dispose();
            _writeLock.Dispose();
        }
    }
}
