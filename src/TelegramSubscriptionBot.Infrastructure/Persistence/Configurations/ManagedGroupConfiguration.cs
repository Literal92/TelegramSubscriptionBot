using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TelegramSubscriptionBot.Domain.Entities;

namespace TelegramSubscriptionBot.Infrastructure.Persistence.Configurations;

public class ManagedGroupConfiguration : IEntityTypeConfiguration<ManagedGroup>
{
    public void Configure(EntityTypeBuilder<ManagedGroup> builder)
    {
        builder.ToTable("managed_groups");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.TelegramChatId).IsRequired();
        builder.HasIndex(x => x.TelegramChatId).IsUnique();
        builder.Property(x => x.Title).HasMaxLength(512).IsRequired();
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.HasIndex(x => x.IsActive);
    }
}
