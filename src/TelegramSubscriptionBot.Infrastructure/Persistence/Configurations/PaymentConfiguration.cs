using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TelegramSubscriptionBot.Domain.Entities;

namespace TelegramSubscriptionBot.Infrastructure.Persistence.Configurations;

public class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("payments");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ConfirmedByAdminTelegramId).IsRequired();
        builder.Property(x => x.ConfirmedAt).IsRequired();
        builder.Property(x => x.NewExpirationDate).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(2000);

        builder.HasOne(x => x.User)
            .WithMany(x => x.Payments)
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Group)
            .WithMany()
            .HasForeignKey(x => x.GroupId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Subscription)
            .WithMany(x => x.Payments)
            .HasForeignKey(x => x.SubscriptionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.SourceTelegramUpdateId)
            .IsUnique()
            .HasFilter("\"SourceTelegramUpdateId\" IS NOT NULL");

        builder.HasIndex(x => new { x.UserId, x.GroupId, x.ConfirmedAt });
    }
}
