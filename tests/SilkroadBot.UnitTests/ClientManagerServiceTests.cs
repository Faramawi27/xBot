using SilkroadBot.Application.Connections;

namespace SilkroadBot.UnitTests;

public sealed class ClientManagerServiceTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(), "xBot-tests", Guid.NewGuid().ToString("N"));

    private string StoragePath => Path.Combine(_directory, "clients.json");

    [Fact]
    public void GetInstances_WhenNoFileExists_ReturnsEmptyList()
    {
        var service = new ClientManagerService(StoragePath);

        Assert.Empty(service.GetInstances());
    }

    [Fact]
    public void SaveInstance_PersistsClientAndCanReadItBack()
    {
        Directory.CreateDirectory(_directory);
        var executable = Path.Combine(_directory, "sro_client.exe");
        File.WriteAllBytes(executable, Array.Empty<byte>());

        var service = new ClientManagerService(StoragePath);
        var saved = service.SaveInstance(new ClientInstance
        {
            Name = "DuckRoad",
            ExecutablePath = executable,
            Locale = "Global",
            ServerProfile = "DuckRoad 1.611"
        });

        var loaded = Assert.Single(service.GetInstances());

        Assert.Equal(saved.Id, loaded.Id);
        Assert.Equal("DuckRoad", loaded.Name);
        Assert.Equal(Path.GetFullPath(executable), loaded.ExecutablePath);
        Assert.Equal("Global", loaded.Locale);
        Assert.Equal("DuckRoad 1.611", loaded.ServerProfile);
    }

    [Fact]
    public void SaveInstance_WithSameId_UpdatesExistingEntry()
    {
        Directory.CreateDirectory(_directory);
        var executable = Path.Combine(_directory, "sro_client.exe");
        File.WriteAllBytes(executable, Array.Empty<byte>());

        var service = new ClientManagerService(StoragePath);
        var first = service.SaveInstance(new ClientInstance
        {
            Name = "Old name",
            ExecutablePath = executable
        });

        service.SaveInstance(new ClientInstance
        {
            Id = first.Id,
            Name = "Updated name",
            ExecutablePath = executable
        });

        var loaded = Assert.Single(service.GetInstances());
        Assert.Equal("Updated name", loaded.Name);
    }

    [Fact]
    public void RemoveInstance_DeletesOnlyRequestedEntry()
    {
        Directory.CreateDirectory(_directory);
        var executable = Path.Combine(_directory, "sro_client.exe");
        File.WriteAllBytes(executable, Array.Empty<byte>());

        var service = new ClientManagerService(StoragePath);
        var first = service.SaveInstance(new ClientInstance
        {
            Name = "First",
            ExecutablePath = executable
        });
        service.SaveInstance(new ClientInstance
        {
            Name = "Second",
            ExecutablePath = executable
        });

        Assert.True(service.RemoveInstance(first.Id));
        Assert.False(service.RemoveInstance(first.Id));
        Assert.Equal("Second", Assert.Single(service.GetInstances()).Name);
    }

    [Fact]
    public void SaveInstance_RejectsMissingExecutable()
    {
        var service = new ClientManagerService(StoragePath);

        Assert.Throws<FileNotFoundException>(() =>
            service.SaveInstance(new ClientInstance
            {
                Name = "Missing",
                ExecutablePath = Path.Combine(_directory, "missing.exe")
            }));
    }

    [Fact]
    public void SaveInstance_RejectsExecutableWithWrongFileName()
    {
        Directory.CreateDirectory(_directory);
        var executable = Path.Combine(_directory, "Silkroad.exe");
        File.WriteAllBytes(executable, Array.Empty<byte>());

        var service = new ClientManagerService(StoragePath);

        Assert.Throws<ArgumentException>(() =>
            service.SaveInstance(new ClientInstance
            {
                Name = "Wrong executable",
                ExecutablePath = executable
            }));

        Assert.False(File.Exists(StoragePath));
    }

    [Fact]
    public void MalformedProfileFile_IsPreservedAndNeverOverwritten()
    {
        Directory.CreateDirectory(_directory);
        const string malformedJson = "{ this is not valid json";
        File.WriteAllText(StoragePath, malformedJson);

        var executable = Path.Combine(_directory, "sro_client.exe");
        File.WriteAllBytes(executable, Array.Empty<byte>());

        var service = new ClientManagerService(StoragePath);

        Assert.Throws<InvalidDataException>(() => service.GetInstances());
        Assert.Throws<InvalidDataException>(() => service.SaveInstance(new ClientInstance
        {
            Name = "DuckRoad",
            ExecutablePath = executable
        }));
        Assert.Throws<InvalidDataException>(() => service.RemoveInstance(Guid.NewGuid()));

        Assert.Equal(malformedJson, File.ReadAllText(StoragePath));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }
}
