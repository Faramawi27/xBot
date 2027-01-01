using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace SilkroadBot.Application.Connections;

/// <summary>
/// A locally saved game-client entry. This stores only client selection metadata;
/// it does not store game credentials or interact with the game process.
/// </summary>
public sealed class ClientInstance
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "Silkroad Client";
    public string ExecutablePath { get; set; } = string.Empty;
    public string Locale { get; set; } = string.Empty;
    public string ServerProfile { get; set; } = string.Empty;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class ClientManagerService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _storagePath;
    private readonly object _sync = new();

    public ClientManagerService()
        : this(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SilkroadBot",
            "client-instances.json"))
    {
    }

    // Public for deterministic tests using a temporary directory.
    public ClientManagerService(string storagePath)
    {
        if (string.IsNullOrWhiteSpace(storagePath))
            throw new ArgumentException("A storage path is required.", nameof(storagePath));

        _storagePath = Path.GetFullPath(storagePath);
    }

    public IReadOnlyList<ClientInstance> GetInstances()
    {
        lock (_sync)
        {
            if (!File.Exists(_storagePath))
                return Array.Empty<ClientInstance>();

            try
            {
                var json = File.ReadAllText(_storagePath);
                var instances = JsonSerializer.Deserialize<List<ClientInstance>>(json, JsonOptions);
                return (instances ?? new List<ClientInstance>())
                    .Where(IsValid)
                    .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                    .ToArray();
            }
            catch (JsonException)
            {
                // Preserve a malformed file for manual recovery rather than overwriting it.
                throw new InvalidDataException(
                    $"The client profile file is invalid and was not changed: {_storagePath}");
            }
        }
    }

    public ClientInstance SaveInstance(ClientInstance instance)
    {
        ArgumentNullException.ThrowIfNull(instance);

        if (string.IsNullOrWhiteSpace(instance.Name))
            throw new ArgumentException("A client name is required.", nameof(instance));

        if (string.IsNullOrWhiteSpace(instance.ExecutablePath))
            throw new ArgumentException("Select the sro_client.exe file first.", nameof(instance));

        var executablePath = Path.GetFullPath(
            Environment.ExpandEnvironmentVariables(instance.ExecutablePath.Trim()));

        if (!File.Exists(executablePath))
            throw new FileNotFoundException("The selected game executable was not found.", executablePath);

        if (!string.Equals(
                Path.GetFileName(executablePath),
                "sro_client.exe",
                StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("The selected file must be sro_client.exe.", nameof(instance));

        lock (_sync)
        {
            var instances = File.Exists(_storagePath)
                ? JsonSerializer.Deserialize<List<ClientInstance>>(
                    File.ReadAllText(_storagePath), JsonOptions) ?? new List<ClientInstance>()
                : new List<ClientInstance>();

            var saved = new ClientInstance
            {
                Id = instance.Id == Guid.Empty ? Guid.NewGuid() : instance.Id,
                Name = instance.Name.Trim(),
                ExecutablePath = executablePath,
                Locale = instance.Locale?.Trim() ?? string.Empty,
                ServerProfile = instance.ServerProfile?.Trim() ?? string.Empty,
                UpdatedAtUtc = DateTime.UtcNow
            };

            var existingIndex = instances.FindIndex(x => x.Id == saved.Id);
            if (existingIndex >= 0)
                instances[existingIndex] = saved;
            else
                instances.Add(saved);

            WriteAtomically(instances);
            return saved;
        }
    }

    public bool RemoveInstance(Guid id)
    {
        if (id == Guid.Empty)
            return false;

        lock (_sync)
        {
            if (!File.Exists(_storagePath))
                return false;

            var instances = JsonSerializer.Deserialize<List<ClientInstance>>(
                File.ReadAllText(_storagePath), JsonOptions) ?? new List<ClientInstance>();

            var removed = instances.RemoveAll(x => x.Id == id) > 0;
            if (removed)
                WriteAtomically(instances);

            return removed;
        }
    }

    private void WriteAtomically(List<ClientInstance> instances)
    {
        var directory = Path.GetDirectoryName(_storagePath);
        if (string.IsNullOrWhiteSpace(directory))
            throw new InvalidOperationException("The client profile storage directory is invalid.");

        Directory.CreateDirectory(directory);

        var temporaryPath = _storagePath + ".tmp";
        var json = JsonSerializer.Serialize(instances, JsonOptions);
        File.WriteAllText(temporaryPath, json);

        // Replace the destination only after the complete JSON has been written.
        File.Move(temporaryPath, _storagePath, overwrite: true);
    }

    private static bool IsValid(ClientInstance instance) =>
        instance is not null &&
        instance.Id != Guid.Empty &&
        !string.IsNullOrWhiteSpace(instance.Name) &&
        !string.IsNullOrWhiteSpace(instance.ExecutablePath);
}
