using Guardou.Domain.Chat;
using Guardou.Domain.Files;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Guardou.Infrastructure.Persistence;

internal sealed class ChatAttachmentConfiguration : IEntityTypeConfiguration<ChatAttachment>
{
    public void Configure(EntityTypeBuilder<ChatAttachment> builder)
    {
        builder.ToTable("ChatAttachments");
        builder.HasKey(attachment => new { attachment.MessageId, attachment.ItemId });

        builder.HasOne<Item>().WithMany().HasForeignKey(attachment => attachment.ItemId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(attachment => attachment.ItemId);
    }
}
