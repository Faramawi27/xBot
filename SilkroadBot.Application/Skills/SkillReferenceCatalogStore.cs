namespace SilkroadBot.Application.Skills;

/// <summary>
/// Application-wide, thread-safe holder for the most recently imported skill
/// reference catalog. The catalog itself is immutable and can be shared by
/// Skills, Attack, and Buff views without duplicating metadata.
/// </summary>
public sealed class SkillReferenceCatalogStore
{
    private SkillReferenceCatalog? current;

    public static SkillReferenceCatalogStore Shared { get; } = new();

    public event Action<SkillReferenceCatalog?>? CatalogChanged;

    public SkillReferenceCatalog? Current => Volatile.Read(ref current);

    public void Publish(SkillReferenceCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        Interlocked.Exchange(ref current, catalog);
        CatalogChanged?.Invoke(catalog);
    }

    public void Clear()
    {
        Interlocked.Exchange(ref current, null);
        CatalogChanged?.Invoke(null);
    }
}
