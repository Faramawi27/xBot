using SilkroadBot.Application.Plugins;

namespace SilkroadBot.Application.Plugins.Events;

/// <summary>
/// In-process event dispatcher foundation. Each subscriber is isolated from failures
/// in other subscribers. A future Python worker transport can implement the same contract.
/// </summary>
public sealed class PluginEventDispatcher
{
    private readonly object _sync = new();
    private readonly PluginPermissionGrantStore _permissionGrants;
    private readonly Dictionary<Guid, Subscription> _subscriptions = [];

    public PluginEventDispatcher(PluginPermissionGrantStore permissionGrants)
    {
        _permissionGrants = permissionGrants ?? throw new ArgumentNullException(nameof(permissionGrants));
    }

    public IDisposable Subscribe(
        string pluginId,
        string eventName,
        Func<PluginEvent, CancellationToken, ValueTask> handler)
    {
        if (string.IsNullOrWhiteSpace(pluginId))
            throw new ArgumentException("A plugin ID is required.", nameof(pluginId));
        if (!TryGetRequiredPermission(eventName, out var requiredPermission))
            throw new ArgumentException("The event name is not supported by this contract version.", nameof(eventName));
        ArgumentNullException.ThrowIfNull(handler);

        if (!_permissionGrants.IsGranted(pluginId, requiredPermission))
            throw new UnauthorizedAccessException("The plugin has not been granted the required event capability.");

        var subscription = new Subscription(this, Guid.NewGuid(), pluginId, eventName, requiredPermission, handler);
        lock (_sync)
            _subscriptions.Add(subscription.Id, subscription);

        return subscription;
    }

    public async Task<PluginEventDispatchResult> PublishAsync(
        PluginEvent pluginEvent,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pluginEvent);
        cancellationToken.ThrowIfCancellationRequested();

        if (!PluginEventContract.IsSupportedVersion(pluginEvent.ContractVersion) ||
            !TryGetRequiredPermission(pluginEvent.EventName, out var requiredPermission))
            throw new NotSupportedException("The event contract or event name is not supported.");

        Subscription[] subscribers;
        lock (_sync)
        {
            subscribers = _subscriptions.Values
                .Where(item => string.Equals(item.EventName, pluginEvent.EventName, StringComparison.Ordinal))
                .OrderBy(item => item.PluginId, StringComparer.Ordinal)
                .ThenBy(item => item.Id)
                .ToArray();
        }

        var delivered = 0;
        var failed = 0;
        var skipped = 0;
        var failures = new List<PluginEventHandlerFailure>();

        foreach (var subscriber in subscribers)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!_permissionGrants.IsGranted(subscriber.PluginId, requiredPermission))
            {
                skipped++;
                continue;
            }

            try
            {
                await subscriber.Handler(pluginEvent, cancellationToken).ConfigureAwait(false);
                delivered++;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                failed++;
                failures.Add(new PluginEventHandlerFailure(
                    subscriber.PluginId,
                    pluginEvent.EventName,
                    DescribeFailure(exception)));
            }
        }

        return new PluginEventDispatchResult(
            pluginEvent.EventId,
            delivered,
            failed,
            skipped,
            Array.AsReadOnly(failures.ToArray()));
    }

    private void Remove(Guid subscriptionId)
    {
        lock (_sync)
            _subscriptions.Remove(subscriptionId);
    }

    private static bool TryGetRequiredPermission(string eventName, out PluginPermission permission)
    {
        switch (eventName)
        {
            case PluginEventContract.CharacterSessionChanged:
                permission = PluginPermission.CharacterRead;
                return true;
            case PluginEventContract.CharacterSkillsChanged:
                permission = PluginPermission.SkillsRead;
                return true;
            case PluginEventContract.InventoryChanged:
                permission = PluginPermission.InventoryRead;
                return true;
            case PluginEventContract.PartyChanged:
                permission = PluginPermission.PartyRead;
                return true;
            case PluginEventContract.PetsChanged:
                permission = PluginPermission.PetsRead;
                return true;
            default:
                permission = default;
                return false;
        }
    }

    private static string DescribeFailure(Exception exception) => exception switch
    {
        TimeoutException => "HANDLER_TIMEOUT",
        UnauthorizedAccessException => "HANDLER_ACCESS_DENIED",
        NotSupportedException => "HANDLER_NOT_SUPPORTED",
        InvalidOperationException => "HANDLER_INVALID_STATE",
        OperationCanceledException => "HANDLER_CANCELLED",
        _ => "HANDLER_FAILED"
    };

    private sealed class Subscription(
        PluginEventDispatcher owner,
        Guid id,
        string pluginId,
        string eventName,
        PluginPermission requiredPermission,
        Func<PluginEvent, CancellationToken, ValueTask> handler) : IDisposable
    {
        private int _disposed;

        public Guid Id { get; } = id;
        public string PluginId { get; } = pluginId;
        public string EventName { get; } = eventName;
        public PluginPermission RequiredPermission { get; } = requiredPermission;
        public Func<PluginEvent, CancellationToken, ValueTask> Handler { get; } = handler;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
                owner.Remove(Id);
        }
    }
}
