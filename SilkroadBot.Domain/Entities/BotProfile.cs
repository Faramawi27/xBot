
namespace SilkroadBot.Domain.Entities;

public sealed class BotProfile
{
    public Guid Id { get; private set; }

    public Guid CharacterId { get; private set; }

    public string Name { get; private set; }

    public bool IsDefault { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public BotProfile(Guid characterId, string name)
    {
        if (characterId == Guid.Empty)
            throw new ArgumentException(
                "Character ID cannot be empty.",
                nameof(characterId));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException(
                "Profile name is required.",
                nameof(name));

        if (name.Length > 64)
            throw new ArgumentException(
                "Profile name is too long.",
                nameof(name));

        Id = Guid.NewGuid();
        CharacterId = characterId;
        Name = name.Trim();
        IsDefault = false;
        CreatedAt = DateTimeOffset.UtcNow;
        UpdatedAt = CreatedAt;
    }

    public void Rename(string newName)
    {
        if (string.IsNullOrWhiteSpace(newName))
            throw new ArgumentException(
                "Profile name is required.",
                nameof(newName));

        if (newName.Length > 64)
            throw new ArgumentException(
                "Profile name is too long.",
                nameof(newName));

        Name = newName.Trim();
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void SetAsDefault(bool isDefault)
    {
        IsDefault = isDefault;
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}
