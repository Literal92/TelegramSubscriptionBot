using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TelegramSubscriptionBot.Domain.Entities;

namespace TelegramSubscriptionBot.Infrastructure.Persistence.Configurations;

public class GroupChatMemberConfiguration : IEntityTypeConfiguration<GroupChatMember>
{
    public void Configure(EntityTypeBuilder<GroupChatMember> builder)
    {
        builder.ToTable("group_chat_members");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.TelegramUserId).IsRequired();
        builder.HasIndex(x => new { x.GroupId, x.TelegramUserId }).IsUnique();
        builder.Property(x => x.Username).HasMaxLength(255);
        builder.Property(x => x.FirstName).HasMaxLength(255).IsRequired();
        builder.Property(x => x.LastName).HasMaxLength(255);
        builder.Property(x => x.TelegramStatus).HasMaxLength(32).IsRequired();
        builder.Property(x => x.IsBot).IsRequired();
        builder.Property(x => x.IsPresent).IsRequired();
        builder.Property(x => x.FirstSeenAt).IsRequired();
        builder.Property(x => x.LastSeenAt).IsRequired();
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.HasIndex(x => new { x.GroupId, x.IsPresent });
        builder.HasOne(x => x.Group)
            .WithMany()
            .HasForeignKey(x => x.GroupId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
