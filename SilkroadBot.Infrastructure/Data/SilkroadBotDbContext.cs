
using Microsoft.EntityFrameworkCore;
using SilkroadBot.Domain.Entities;

namespace SilkroadBot.Infrastructure.Data;

public sealed class SilkroadBotDbContext : DbContext
{
    public SilkroadBotDbContext(
        DbContextOptions<SilkroadBotDbContext> options)
        : base(options)
    {
    }

    public DbSet<GameServer> GameServers => Set<GameServer>();

    public DbSet<Character> Characters => Set<Character>();

    public DbSet<BotProfile> BotProfiles => Set<BotProfile>();

    public DbSet<PluginPermissionGrantEntity> PluginPermissionGrants => Set<PluginPermissionGrantEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<PluginPermissionGrantEntity>(entity =>
        {
            entity.ToTable("PluginPermissionGrants");
            entity.HasKey(grant => new { grant.PluginId, grant.Permission });
            entity.Property(grant => grant.PluginId).HasMaxLength(64).IsRequired();
            entity.Property(grant => grant.Permission).IsRequired();
        });

        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(SilkroadBotDbContext).Assembly);
    }
}
