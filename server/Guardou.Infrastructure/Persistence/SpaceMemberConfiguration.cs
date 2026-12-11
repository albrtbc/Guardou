using Guardou.Domain.Spaces;
using Guardou.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Guardou.Infrastructure.Persistence;

internal sealed class SpaceMemberConfiguration : IEntityTypeConfiguration<SpaceMember>
{
    public void Configure(EntityTypeBuilder<SpaceMember> builder)
    {
        builder.ToTable("SpaceMembers");
        builder.HasKey(member => new { member.SpaceId, member.UserId });
        builder.Property(member => member.Added).HasConversion<DateTimeOffsetToBinaryConverter>();

        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(member => member.UserId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(member => member.UserId);
    }
}
