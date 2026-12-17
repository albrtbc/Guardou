using Guardou.Domain.Files;
using Guardou.Domain.Spaces;
using Guardou.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Guardou.Infrastructure.Persistence;

internal sealed class SpaceConfiguration : IEntityTypeConfiguration<Space>
{
    public void Configure(EntityTypeBuilder<Space> builder)
    {
        builder.ToTable("Spaces");
        builder.HasKey(space => space.Id);
        builder.Property(space => space.Name).HasMaxLength(SpaceNameRule.MaximumLength);
        builder.Property(space => space.Icon).HasMaxLength(SpaceIcons.MaximumLength);
        builder.Property(space => space.Color).HasMaxLength(SpaceColors.MaximumLength);
        builder.Property(space => space.Created).HasConversion<DateTimeOffsetToBinaryConverter>();
        builder.Property(space => space.KeyEnvelope)
            .HasConversion((ValueConverter)new SpaceKeyEnvelopeConverter())
            .HasMaxLength(SpaceKeyEnvelopeConverter.MaximumLength);
        builder.Ignore(space => space.IsEncrypted);

        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(space => space.OwnerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(space => space.Members).WithOne().HasForeignKey(member => member.SpaceId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(space => space.Members).AutoInclude();

        builder.HasOne<Item>().WithMany().HasForeignKey(space => space.ChatFolderId).OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(space => space.OwnerId);
        builder.HasIndex(space => space.ChatFolderId);
    }
}
