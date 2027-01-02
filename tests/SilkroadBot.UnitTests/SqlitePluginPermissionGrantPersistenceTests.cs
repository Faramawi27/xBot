using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SilkroadBot.Application.Plugins;
using SilkroadBot.Infrastructure.Data;
using SilkroadBot.Infrastructure.Plugins;

namespace SilkroadBot.UnitTests;

public sealed class SqlitePluginPermissionGrantPersistenceTests
{
    [Fact]
    public void Grants_SurviveStoreRecreation_AndRevocationsArePersisted()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<SilkroadBotDbContext>()
            .UseSqlite(connection)
            .Options;
        var factory = new TestContextFactory(options);

        using (var setup = factory.CreateDbContext())
            setup.Database.EnsureCreated();

        var persistence = new SqlitePluginPermissionGrantPersistence(factory);
        var firstStore = new PluginPermissionGrantStore(persistence);
        firstStore.Grant("sample.plugin", PluginPermission.CharacterRead);
        firstStore.Grant("sample.plugin", PluginPermission.SkillsRead);

        var reloadedStore = new PluginPermissionGrantStore(persistence);
        Assert.True(reloadedStore.IsGranted("sample.plugin", PluginPermission.CharacterRead));
        Assert.True(reloadedStore.IsGranted("sample.plugin", PluginPermission.SkillsRead));

        Assert.True(reloadedStore.Revoke("sample.plugin", PluginPermission.SkillsRead));

        var finalStore = new PluginPermissionGrantStore(persistence);
        Assert.True(finalStore.IsGranted("sample.plugin", PluginPermission.CharacterRead));
        Assert.False(finalStore.IsGranted("sample.plugin", PluginPermission.SkillsRead));
    }

    private sealed class TestContextFactory(DbContextOptions<SilkroadBotDbContext> options)
        : IDbContextFactory<SilkroadBotDbContext>
    {
        public SilkroadBotDbContext CreateDbContext() => new(options);

        public Task<SilkroadBotDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(CreateDbContext());
    }
}
