
namespace SilkroadBot.Domain.Entities;

public sealed class Character
{
    public Guid Id { get; private set; }

    public Guid ServerId { get; private set; }

    public string Name { get; private set; }

    public int Level { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Character(Guid serverId, string name, int level = 1)
    {
        if (serverId == Guid.Empty)
            throw new ArgumentException(
                "Server ID cannot be empty.",
                nameof(serverId));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException(
                "Character name is required.",
                nameof(name));

        if (name.Length > 64)
            throw new ArgumentException(
                "Character name is too long.",
                nameof(name));

        if (level < 1)
            throw new ArgumentOutOfRangeException(
                nameof(level),
                "Level must be at least 1.");

        Id = Guid.NewGuid();
        ServerId = serverId;
        Name = name.Trim();
        Level = level;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    public void Rename(string newName)
    {
        if (string.IsNullOrWhiteSpace(newName))
            throw new ArgumentException(
                "Character name is required.",
                nameof(newName));

        if (newName.Length > 64)
            throw new ArgumentException(
                "Character name is too long.",
                nameof(newName));

        Name = newName.Trim();
    }

    public void UpdateLevel(int newLevel)
    {
        if (newLevel < 1)
            throw new ArgumentOutOfRangeException(
                nameof(newLevel));

        Level = newLevel;
    }
}
