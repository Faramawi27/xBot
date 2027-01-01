
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace SilkroadBot.Infrastructure.Data;

public sealed class SilkroadBotDbContextFactory
    : IDesignTimeDbContextFactory<SilkroadBotDbContext>
{
    public SilkroadBotDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder =
            new DbContextOptionsBuilder<SilkroadBotDbContext>();

        optionsBuilder.UseSqlite(
            "Data Source=silkroadbot.db");

        return new SilkroadBotDbContext(optionsBuilder.Options);
    }
}
