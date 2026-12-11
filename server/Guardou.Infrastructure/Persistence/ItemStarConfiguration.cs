using Guardou.Domain.Files;
using Guardou.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Guardou.Infrastructure.Persistence;

internal sealed class ItemStarConfiguration : IEntityTypeConfiguration<ItemStar>
{
    public void Configure(EntityTypeBuilder<ItemStar> builder)
    {
        builder.ToTable("ItemStars");
        builder.HasKey(star => new { star.UserId, star.ItemId });
        builder.Property(star => star.Starred).HasConversion<DateTimeOffsetToBinaryConverter>();

        builder.HasOne<Item>().WithMany().HasForeignKey(star => star.ItemId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(star => star.UserId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(star => star.ItemId);
    }
}
