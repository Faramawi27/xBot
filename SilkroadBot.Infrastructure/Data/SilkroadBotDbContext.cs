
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

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(SilkroadBotDbContext).Assembly);
    }
}
