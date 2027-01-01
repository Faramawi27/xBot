
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SilkroadBot.Domain.Entities;

namespace SilkroadBot.Infrastructure.Data.Configurations;

public sealed class BotProfileConfiguration
    : IEntityTypeConfiguration<BotProfile>
{
    public void Configure(EntityTypeBuilder<BotProfile> builder)
    {
        builder.ToTable("BotProfiles");

        builder.HasKey(profile => profile.Id);

        builder.Property(profile => profile.CharacterId)
            .IsRequired();

        builder.Property(profile => profile.Name)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(profile => profile.IsDefault)
            .IsRequired();

        builder.Property(profile => profile.CreatedAt)
            .IsRequired();

        builder.Property(profile => profile.UpdatedAt)
            .IsRequired();

        builder.HasIndex(profile => profile.CharacterId);

        builder.HasIndex(profile => new
        {
            profile.CharacterId,
            profile.Name
        }).IsUnique();

        // A character can have only one default profile.
        builder.HasIndex(profile => profile.CharacterId)
            .IsUnique()
            .HasFilter("\"IsDefault\" = 1");

        builder.HasOne<Character>()
            .WithMany()
            .HasForeignKey(profile => profile.CharacterId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
