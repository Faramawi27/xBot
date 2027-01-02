using SilkroadBot.Application.Plugins.Events;

namespace SilkroadBot.Application.Plugins.Runtime;

/// <summary>
/// Connects permission-approved in-process plugin events to an isolated worker's stdin IPC channel.
/// </summary>
public sealed class PluginWorkerEventBridge
{
    private readonly PluginEventDispatcher _dispatcher;

    public PluginWorkerEventBridge(PluginEventDispatcher dispatcher)
    {
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
    }

    public IDisposable Attach(IPluginWorkerSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var subscriptions = new List<IDisposable>(5);

        TrySubscribe(PluginEventContract.CharacterSessionChanged);
        TrySubscribe(PluginEventContract.CharacterSkillsChanged);
        TrySubscribe(PluginEventContract.InventoryChanged);
        TrySubscribe(PluginEventContract.PartyChanged);
        TrySubscribe(PluginEventContract.PetsChanged);

        return new SubscriptionSet(subscriptions);

        void TrySubscribe(string eventName)
        {
            try
            {
                subscriptions.Add(_dispatcher.Subscribe(
                    session.PluginId,
                    eventName,
                    (pluginEvent, cancellationToken) =>
                        session.SendEventAsync(pluginEvent, cancellationToken)));
            }
            catch (UnauthorizedAccessException)
            {
                // Manifest requests are not grants. An event stream is attached only
                // when the user has explicitly granted its corresponding capability.
            }
        }
    }

    private sealed class SubscriptionSet(List<IDisposable> subscriptions) : IDisposable
    {
        private int _disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
                return;

            foreach (var subscription in subscriptions)
                subscription.Dispose();
            subscriptions.Clear();
        }
    }
}
