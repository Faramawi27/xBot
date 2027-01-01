
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SilkroadBot.Domain.Entities;

namespace SilkroadBot.Infrastructure.Data.Configurations;

public sealed class CharacterConfiguration
    : IEntityTypeConfiguration<Character>
{
    public void Configure(EntityTypeBuilder<Character> builder)
    {
        builder.ToTable("Characters");

        builder.HasKey(character => character.Id);

        builder.Property(character => character.ServerId)
            .IsRequired();

        builder.Property(character => character.Name)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(character => character.Level)
            .IsRequired();

        builder.Property(character => character.CreatedAt)
            .IsRequired();

        builder.HasIndex(character => character.ServerId);

        builder.HasIndex(character => new
        {
            character.ServerId,
            character.Name
        }).IsUnique();

        builder.HasOne<GameServer>()
            .WithMany()
            .HasForeignKey(character => character.ServerId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
