using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TelegramSubscriptionBot.Domain.Entities;

namespace TelegramSubscriptionBot.Infrastructure.Persistence.Configurations;

public class ProcessedTelegramUpdateConfiguration : IEntityTypeConfiguration<ProcessedTelegramUpdate>
{
    public void Configure(EntityTypeBuilder<ProcessedTelegramUpdate> builder)
    {
        builder.ToTable("processed_telegram_updates");
        builder.HasKey(x => x.UpdateId);
        builder.Property(x => x.ProcessedAt).IsRequired();
    }
}
