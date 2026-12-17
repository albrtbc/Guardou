using Guardou.Domain.Chat;
using Guardou.Domain.Spaces;
using Guardou.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Guardou.Infrastructure.Persistence;

internal sealed class ChatMessageConfiguration : IEntityTypeConfiguration<ChatMessage>
{
    public void Configure(EntityTypeBuilder<ChatMessage> builder)
    {
        builder.ToTable("ChatMessages");
        builder.HasKey(message => message.Id);
        builder.Property(message => message.Id).ValueGeneratedOnAdd();
        builder.Property(message => message.Created).HasConversion<DateTimeOffsetToBinaryConverter>();

        builder.HasOne<Space>().WithMany().HasForeignKey(message => message.SpaceId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(message => message.SenderId).OnDelete(DeleteBehavior.SetNull);
        builder.HasMany(message => message.Attachments).WithOne().HasForeignKey(attachment => attachment.MessageId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(message => message.Attachments).AutoInclude();

        builder.HasIndex(message => new { message.SpaceId, message.Id });
        builder.HasIndex(message => message.SenderId);
    }
}
