
namespace SilkroadBot.Domain.Entities;

public sealed class GameServer
{
    public Guid Id { get; private set; }

    public string Name { get; private set; }

    public string Version { get; private set; }

    public string Locale { get; private set; }

    public bool IsEnabled { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public GameServer(
        string name,
        string version,
        string locale)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException(
                "Server name is required.",
                nameof(name));

        if (string.IsNullOrWhiteSpace(version))
            throw new ArgumentException(
                "Server version is required.",
                nameof(version));

        if (string.IsNullOrWhiteSpace(locale))
            throw new ArgumentException(
                "Server locale is required.",
                nameof(locale));

        Id = Guid.NewGuid();
        Name = name.Trim();
        Version = version.Trim();
        Locale = locale.Trim();
        IsEnabled = true;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    public void Rename(string newName)
    {
        if (string.IsNullOrWhiteSpace(newName))
            throw new ArgumentException(
                "Server name is required.",
                nameof(newName));

        Name = newName.Trim();
    }

    public void Enable()
    {
        IsEnabled = true;
    }

    public void Disable()
    {
        IsEnabled = false;
    }
}
