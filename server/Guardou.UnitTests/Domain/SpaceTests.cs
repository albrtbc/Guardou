using Guardou.Domain.Spaces;

namespace Guardou.UnitTests.Domain;

public sealed class SpaceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void GivesAccessToTheOwnerAndTheMembers()
    {
        Space space = Space.Create(new SpaceLook("Family", "home", "blue"), "owner", Now, keyEnvelope: null);

        space.AddMember("member", Now);
        space.AddMember("member", Now);
        space.AddMember("owner", Now);

        Assert.True(space.HasAccess("owner"));
        Assert.True(space.HasAccess("member"));
        Assert.False(space.HasAccess("other"));
        Assert.Equal(["owner", "member"], space.UserIds());
    }

    [Fact]
    public void RemovesAMember()
    {
        Space space = Space.Create(new SpaceLook("Family", "home", "blue"), "owner", Now, keyEnvelope: null);
        space.AddMember("member", Now);

        space.RemoveMember("member");

        Assert.False(space.HasAccess("member"));
        Assert.Empty(space.Members);
    }

    [Fact]
    public void ChangesOnlyTheKeyOfAnEncryptedSpace()
    {
        SpaceLook look = new("Family", "home", "blue");
        Space plain = Space.Create(look, "owner", Now, keyEnvelope: null);
        Space encrypted = Space.Create(look, "owner", Now, new SpaceKeyEnvelope(1, [1], [2]));
        SpaceKeyEnvelope changed = new(2, [3], [4]);

        encrypted.ChangeKeyEnvelope(changed);

        Assert.False(plain.IsEncrypted);
        Assert.Same(changed, encrypted.KeyEnvelope);
        Assert.Throws<InvalidOperationException>(() => plain.ChangeKeyEnvelope(changed));
    }

    [Theory]
    [InlineData("  Family ", "Family")]
    [InlineData("", null)]
    [InlineData("   ", null)]
    public void NormalizesTheName(string name, string? expected)
    {
        Assert.Equal(expected, SpaceNameRule.TryNormalize(name));
    }

    [Fact]
    public void RefusesALongName()
    {
        Assert.NotNull(SpaceNameRule.TryNormalize(new string('a', SpaceNameRule.MaximumLength)));
        Assert.Null(SpaceNameRule.TryNormalize(new string('a', SpaceNameRule.MaximumLength + 1)));
    }

    [Fact]
    public void AcceptsOnlyKnownIcons()
    {
        Assert.True(SpaceIcons.IsValid("folder"));
        Assert.False(SpaceIcons.IsValid("Folder"));
        Assert.All(SpaceIcons.All, icon => Assert.True(icon.Length <= SpaceIcons.MaximumLength));
    }

    [Fact]
    public void AcceptsOnlyKnownColors()
    {
        Assert.True(SpaceColors.IsValid(SpaceColors.Default));
        Assert.False(SpaceColors.IsValid("#ff0000"));
        Assert.All(SpaceColors.All, color => Assert.True(color.Length <= SpaceColors.MaximumLength));
    }
}
