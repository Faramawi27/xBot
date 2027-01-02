using SilkroadBot.Application.Plugins;

namespace SilkroadBot.Application.Plugins.Runtime;

/// <summary>Owns plugin worker process lifetimes; process-started is not equivalent to plugin-ready.</summary>
public sealed class PluginWorkerSupervisor : IAsyncDisposable
{
    private readonly object _sync = new();
    private readonly IPluginWorkerLauncher _launcher;
    private readonly PluginWorkerLaunchOptions _options;
    private readonly PluginWorkerEventBridge? _eventBridge;
    private readonly PluginCapabilityBroker? _capabilityBroker;
    private readonly PluginUiPanelStore? _uiPanels;
    private readonly Dictionary<string, IDisposable> _eventSubscriptions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IPluginWorkerSession> _sessions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, PluginWorkerStatus> _statuses = new(StringComparer.Ordinal);
    private bool _disposed;

    public PluginWorkerSupervisor(
        IPluginWorkerLauncher launcher,
        PluginWorkerLaunchOptions? options = null,
        PluginWorkerEventBridge? eventBridge = null,
        PluginCapabilityBroker? capabilityBroker = null,
        PluginUiPanelStore? uiPanels = null)
    {
        _launcher = launcher ?? throw new ArgumentNullException(nameof(launcher));
        _options = options ?? new PluginWorkerLaunchOptions();
        _eventBridge = eventBridge;
        _capabilityBroker = capabilityBroker;
        _uiPanels = uiPanels;
        if (_options.GracefulShutdownTimeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(options), "Shutdown timeout must be positive.");
    }

    public event Action<PluginWorkerStatus>? StatusChanged;

    public IReadOnlyList<PluginWorkerStatus> GetStatuses()
    {
        lock (_sync)
            return _statuses.Values.OrderBy(item => item.PluginId, StringComparer.Ordinal).ToArray();
    }

    public PluginWorkerStatus? GetStatus(string pluginId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginId);
        lock (_sync)
            return _statuses.GetValueOrDefault(pluginId);
    }

    public async Task<PluginWorkerStatus> StartAsync(
        PluginDescriptor plugin,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plugin);
        var pluginId = plugin.Manifest.Id;
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_sessions.ContainsKey(pluginId))
                throw new InvalidOperationException("A worker for this plugin is already running.");
            if (_statuses.TryGetValue(pluginId, out var current) &&
                current.State is PluginWorkerState.Starting or PluginWorkerState.Ready or PluginWorkerState.Stopping)
                throw new InvalidOperationException("A worker for this plugin is already active.");
            SetStatusLocked(new PluginWorkerStatus(pluginId, PluginWorkerState.Starting, DateTimeOffset.UtcNow));
        }

        try
        {
            _uiPanels?.Clear(pluginId);
            var session = await _launcher.LaunchAsync(plugin, cancellationToken).ConfigureAwait(false);
            lock (_sync)
            {
                if (_disposed)
                {
                    _ = session.DisposeAsync();
                    throw new ObjectDisposedException(nameof(PluginWorkerSupervisor));
                }

                if (_sessions.ContainsKey(pluginId))
                {
                    _ = session.DisposeAsync();
                    throw new InvalidOperationException("A worker for this plugin is already running.");
                }

                _sessions.Add(pluginId, session);
                if (_capabilityBroker is not null)
                    session.SetRequestHandler((request, _) => ValueTask.FromResult(_capabilityBroker.Handle(pluginId, request)));
                if (_eventBridge is not null)
                    _eventSubscriptions[pluginId] = _eventBridge.Attach(session);
                var status = new PluginWorkerStatus(pluginId, PluginWorkerState.Ready, DateTimeOffset.UtcNow);
                SetStatusLocked(status);
                _ = ObserveExitAsync(session);
                return status;
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            SetStatus(new PluginWorkerStatus(pluginId, PluginWorkerState.Stopped, DateTimeOffset.UtcNow));
            throw;
        }
        catch
        {
            SetStatus(new PluginWorkerStatus(pluginId, PluginWorkerState.Failed, DateTimeOffset.UtcNow, "WORKER_START_FAILED"));
            throw;
        }
    }


    public ValueTask SendUiActionAsync(
        string pluginId,
        string actionId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginId);
        ArgumentException.ThrowIfNullOrWhiteSpace(actionId);
        IPluginWorkerSession session;
        lock (_sync)
        {
            if (!_sessions.TryGetValue(pluginId, out session!))
                throw new InvalidOperationException("The plugin worker is not running.");
            if (!_statuses.TryGetValue(pluginId, out var status) || status.State != PluginWorkerState.Ready)
                throw new InvalidOperationException("The plugin worker is not ready.");
        }
        return session.SendUiActionAsync(actionId, cancellationToken);
    }

    public ValueTask SendUiControlChangedAsync(
        string pluginId,
        string controlId,
        string value,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginId);
        IPluginWorkerSession session;
        lock (_sync)
        {
            if (!_sessions.TryGetValue(pluginId, out session!))
                throw new InvalidOperationException("The plugin worker is not running.");
            if (!_statuses.TryGetValue(pluginId, out var status) || status.State != PluginWorkerState.Ready)
                throw new InvalidOperationException("The plugin worker is not ready.");
        }
        return session.SendUiControlChangedAsync(controlId, value, cancellationToken);
    }

    public async Task StopAsync(string pluginId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginId);
        IPluginWorkerSession? session;
        lock (_sync)
        {
            _sessions.TryGetValue(pluginId, out session);
            if (session is null)
                return;
            SetStatusLocked(new PluginWorkerStatus(pluginId, PluginWorkerState.Stopping, DateTimeOffset.UtcNow));
        }

        try
        {
            await session.SendShutdownAsync(cancellationToken).ConfigureAwait(false);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(_options.GracefulShutdownTimeout);
            try
            {
                await session.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                session.Kill();
                await session.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
            }
        }
        finally
        {
            var ownsDisposal = false;
            lock (_sync)
            {
                if (_sessions.TryGetValue(pluginId, out var current) && ReferenceEquals(current, session))
                {
                    _sessions.Remove(pluginId);
                    if (_eventSubscriptions.Remove(pluginId, out var eventSubscription))
                        eventSubscription.Dispose();
                    SetStatusLocked(new PluginWorkerStatus(pluginId, PluginWorkerState.Stopped, DateTimeOffset.UtcNow));
                    ownsDisposal = true;
                }
            }

            if (ownsDisposal)
            {
                _uiPanels?.Clear(pluginId);
                await session.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    private async Task ObserveExitAsync(IPluginWorkerSession session)
    {
        try
        {
            await session.WaitForExitAsync().ConfigureAwait(false);
            var ownsDisposal = false;
            lock (_sync)
            {
                if (_sessions.TryGetValue(session.PluginId, out var current) && ReferenceEquals(current, session) &&
                    (!_statuses.TryGetValue(session.PluginId, out var status) || status.State != PluginWorkerState.Stopping))
                {
                    _sessions.Remove(session.PluginId);
                    if (_eventSubscriptions.Remove(session.PluginId, out var eventSubscription))
                        eventSubscription.Dispose();
                    SetStatusLocked(new PluginWorkerStatus(session.PluginId, PluginWorkerState.Stopped, DateTimeOffset.UtcNow));
                    ownsDisposal = true;
                }
            }
            if (ownsDisposal)
            {
                _uiPanels?.Clear(session.PluginId);
                await session.DisposeAsync().ConfigureAwait(false);
            }
        }
        catch
        {
            var ownsDisposal = false;
            lock (_sync)
            {
                if (_sessions.TryGetValue(session.PluginId, out var current) && ReferenceEquals(current, session))
                {
                    _sessions.Remove(session.PluginId);
                    if (_eventSubscriptions.Remove(session.PluginId, out var eventSubscription))
                        eventSubscription.Dispose();
                    SetStatusLocked(new PluginWorkerStatus(session.PluginId, PluginWorkerState.Failed, DateTimeOffset.UtcNow, "WORKER_MONITOR_FAILED"));
                    ownsDisposal = true;
                }
            }
            if (ownsDisposal)
            {
                _uiPanels?.Clear(session.PluginId);
                await session.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    private void SetStatus(PluginWorkerStatus status)
    {
        lock (_sync)
            SetStatusLocked(status);
    }

    private void SetStatusLocked(PluginWorkerStatus status)
    {
        _statuses[status.PluginId] = status;
        var handlers = StatusChanged;
        if (handlers is null)
            return;

        foreach (Action<PluginWorkerStatus> handler in handlers.GetInvocationList())
        {
            try { handler(status); }
            catch { /* A UI/diagnostics subscriber must not break worker lifecycle. */ }
        }
    }

    public async ValueTask DisposeAsync()
    {
        KeyValuePair<string, IPluginWorkerSession>[] sessions;
        lock (_sync)
        {
            if (_disposed)
                return;
            _disposed = true;
            sessions = _sessions.ToArray();
        }

        foreach (var (pluginId, _) in sessions)
        {
            try { await StopAsync(pluginId).ConfigureAwait(false); }
            catch { /* Continue shutting down other workers. */ }
        }
    }
}
