namespace SilkroadBot.Application.Skills;

/// <summary>
/// Provides one enriched learned-skill view to Skills, Attack, and Buff consumers.
/// It combines session-observed skills with optional reference metadata while
/// keeping observed skills authoritative and session-isolated.
/// </summary>
public sealed class CharacterSkillPresentationService
{
    private readonly CharacterSkillStateStore stateStore;
    private readonly SkillReferenceCatalogStore catalogStore;
    private readonly CharacterSkillSnapshotEnricher enricher;

    public static CharacterSkillPresentationService Shared { get; } = new(
        CharacterSkillStateStore.Shared,
        SkillReferenceCatalogStore.Shared,
        new CharacterSkillSnapshotEnricher());

    public CharacterSkillPresentationService(
        CharacterSkillStateStore stateStore,
        SkillReferenceCatalogStore catalogStore,
        CharacterSkillSnapshotEnricher enricher)
    {
        this.stateStore = stateStore ?? throw new ArgumentNullException(nameof(stateStore));
        this.catalogStore = catalogStore ?? throw new ArgumentNullException(nameof(catalogStore));
        this.enricher = enricher ?? throw new ArgumentNullException(nameof(enricher));

        this.stateStore.SnapshotChanged += OnSnapshotChanged;
        this.catalogStore.CatalogChanged += OnCatalogChanged;
    }

    /// <summary>
    /// Raised with enriched snapshots when learned skills or reference metadata change.
    /// A null snapshot means the session has been cleared.
    /// </summary>
    public event Action<Guid, CharacterSkillSnapshot?>? SnapshotChanged;

    public CharacterSkillSnapshot? GetCurrent(Guid sessionId)
    {
        var observed = stateStore.GetCurrent(sessionId);
        return observed is null ? null : enricher.Enrich(observed, catalogStore.Current);
    }

    private void OnSnapshotChanged(Guid sessionId, CharacterSkillSnapshot? snapshot)
    {
        SnapshotChanged?.Invoke(
            sessionId,
            snapshot is null ? null : enricher.Enrich(snapshot, catalogStore.Current));
    }

    private void OnCatalogChanged(SkillReferenceCatalog? catalog)
    {
        foreach (var sessionId in stateStore.GetSessionIds())
        {
            var observed = stateStore.GetCurrent(sessionId);
            if (observed is not null)
                SnapshotChanged?.Invoke(sessionId, enricher.Enrich(observed, catalog));
        }
    }
}
