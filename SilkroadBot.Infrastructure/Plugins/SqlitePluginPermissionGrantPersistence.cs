using Microsoft.EntityFrameworkCore;
using SilkroadBot.Application.Plugins;
using SilkroadBot.Infrastructure.Data;

namespace SilkroadBot.Infrastructure.Plugins;

/// <summary>Persists plugin permission grants in xBot's existing SQLite database.</summary>
public sealed class SqlitePluginPermissionGrantPersistence(
    IDbContextFactory<SilkroadBotDbContext> contextFactory) : IPluginPermissionGrantPersistence
{
    public IReadOnlyDictionary<string, IReadOnlyList<PluginPermission>> Load()
    {
        using var context = contextFactory.CreateDbContext();
        var rows = context.PluginPermissionGrants.AsNoTracking().ToArray();
        return rows
            .Where(row => Enum.IsDefined(typeof(PluginPermission), row.Permission))
            .GroupBy(row => row.PluginId, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<PluginPermission>)Array.AsReadOnly(
                    group.Select(row => (PluginPermission)row.Permission).Distinct().Order().ToArray()),
                StringComparer.Ordinal);
    }

    public void Save(IReadOnlyDictionary<string, IReadOnlyList<PluginPermission>> grants)
    {
        ArgumentNullException.ThrowIfNull(grants);
        using var context = contextFactory.CreateDbContext();
        using var transaction = context.Database.BeginTransaction();
        context.PluginPermissionGrants.RemoveRange(context.PluginPermissionGrants);
        foreach (var (pluginId, permissions) in grants)
        {
            foreach (var permission in permissions.Distinct())
            {
                if (!Enum.IsDefined(permission))
                    throw new ArgumentOutOfRangeException(nameof(grants), "Unknown plugin permission.");
                context.PluginPermissionGrants.Add(new PluginPermissionGrantEntity
                {
                    PluginId = pluginId,
                    Permission = (int)permission
                });
            }
        }
        context.SaveChanges();
        transaction.Commit();
    }
}
