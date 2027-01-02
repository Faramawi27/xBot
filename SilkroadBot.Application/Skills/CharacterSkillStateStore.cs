namespace SilkroadBot.Application.Skills;

/// <summary>
/// Holds the latest immutable learned-skill snapshot for the active character.
/// Adapters publish observed state; consumers such as Skills, Attack, and Buff
/// read the same snapshot instead of maintaining separate skill lists.
/// </summary>
public sealed class CharacterSkillStateStore
{
    private readonly object gate = new();
    private CharacterSkillSnapshot? current;

    public event Action<CharacterSkillSnapshot?>? SnapshotChanged;

    public CharacterSkillSnapshot? Current
    {
        get
        {
            lock (gate)
                return current;
        }
    }

    public void Publish(CharacterSkillSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        lock (gate)
            current = snapshot;

        SnapshotChanged?.Invoke(snapshot);
    }

    public void Clear()
    {
        var hadSnapshot = false;

        lock (gate)
        {
            hadSnapshot = current is not null;
            current = null;
        }

        if (hadSnapshot)
            SnapshotChanged?.Invoke(null);
    }
}
