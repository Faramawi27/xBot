
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SilkroadBot.Domain.Entities;

namespace SilkroadBot.Infrastructure.Data.Configurations;

public sealed class GameServerConfiguration
    : IEntityTypeConfiguration<GameServer>
{
    public void Configure(EntityTypeBuilder<GameServer> builder)
    {
        builder.ToTable("GameServers");

        builder.HasKey(server => server.Id);

        builder.Property(server => server.Name)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(server => server.Version)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(server => server.Locale)
            .IsRequired()
            .HasMaxLength(20);

        builder.Property(server => server.IsEnabled)
            .IsRequired();

        builder.Property(server => server.CreatedAt)
            .IsRequired();

        builder.HasIndex(server => server.Name);
    }
}
