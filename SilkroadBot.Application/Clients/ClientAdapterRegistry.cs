namespace SilkroadBot.Application.Clients;

/// <summary>Resolves client adapters without coupling them to server addresses.</summary>
public sealed class ClientAdapterRegistry
{
    private readonly IReadOnlyList<IClientAdapter> adapters;

    public ClientAdapterRegistry(IEnumerable<IClientAdapter> adapters)
    {
        ArgumentNullException.ThrowIfNull(adapters);
        var registered = adapters.ToArray();

        if (registered.Any(adapter => adapter is null))
            throw new ArgumentException("Adapter registrations cannot contain null.", nameof(adapters));

        var duplicateId = registered
            .GroupBy(adapter => adapter.Id, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(group => string.IsNullOrWhiteSpace(group.Key) || group.Count() > 1);

        if (duplicateId is not null)
            throw new ArgumentException("Client adapter IDs must be non-empty and unique.", nameof(adapters));

        adapters = registered;
        this.adapters = Array.AsReadOnly(registered);
    }

    public IReadOnlyList<IClientAdapter> GetAll() => adapters;

    /// <summary>
    /// Resolves learned-skill telemetry only when the selected client adapter
    /// explicitly implements that capability.
    /// </summary>
    public IClientSkillAdapter? FindSkillAdapter(string clientVersion) =>
        Find(clientVersion) as IClientSkillAdapter;

    /// <summary>
    /// Resolves login/selected-character telemetry only when the adapter explicitly
    /// implements that capability. Ordinary client identification is insufficient.
    /// </summary>
    public ICharacterSessionProvider? FindCharacterSessionProvider(string clientVersion) =>
        Find(clientVersion) as ICharacterSessionProvider;

    /// <summary>
    /// Resolves the optional per-process telemetry factory only when the matching
    /// adapter explicitly implements the isolated session-factory capability.
    /// </summary>
    public IClientSessionTelemetryFactory? FindSessionTelemetryFactory(string clientVersion) =>
        Find(clientVersion) as IClientSessionTelemetryFactory;

    public IClientAdapter? Find(string clientVersion)
    {
        if (string.IsNullOrWhiteSpace(clientVersion))
            return null;

        return adapters.FirstOrDefault(adapter =>
            adapter.SupportsClientVersion(clientVersion.Trim()));
    }
}
