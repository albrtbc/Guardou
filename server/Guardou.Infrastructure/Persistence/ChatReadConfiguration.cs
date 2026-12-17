using Guardou.Domain.Chat;
using Guardou.Domain.Spaces;
using Guardou.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Guardou.Infrastructure.Persistence;

internal sealed class ChatReadConfiguration : IEntityTypeConfiguration<ChatRead>
{
    public void Configure(EntityTypeBuilder<ChatRead> builder)
    {
        builder.ToTable("ChatReads");
        builder.HasKey(read => new { read.SpaceId, read.UserId });
        builder.Property(read => read.LastRead).HasConversion<DateTimeOffsetToBinaryConverter>();

        builder.HasOne<Space>().WithMany().HasForeignKey(read => read.SpaceId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(read => read.UserId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(read => read.UserId);
    }
}
