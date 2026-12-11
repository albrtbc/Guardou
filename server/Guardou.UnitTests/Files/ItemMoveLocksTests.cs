using Guardou.Application.Files;
using Guardou.Domain.Files;

namespace Guardou.UnitTests.Files;

public sealed class ItemMoveLocksTests
{
    private const string Alice = "alice";

    private readonly FakeItemStore _store = new();
    private readonly ItemMoveLocks _locks = new();

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TwoMembersOfASpaceTakeTheLockOfItsTree()
    {
        TreeBuilder space = new(_store, "space");
        Item folder = space.Folder(space.Root, "docs");

        SemaphoreSlim alice = await _locks.ForTreeAsync(_store, Alice, ItemId.Format(folder.Id), CancellationToken);
        SemaphoreSlim bob = await _locks.ForTreeAsync(_store, "bob", ItemId.Format(folder.Id), CancellationToken);
        SemaphoreSlim upload = await _locks.ForTreeAsync(_store, "bob", folder.Id, CancellationToken);

        Assert.Same(alice, bob);
        Assert.Same(alice, upload);
        Assert.Same(_locks.For("space"), alice);
        Assert.NotSame(_locks.For(Alice), alice);
    }

    [Theory]
    [InlineData(OwnedItems.RootAlias)]
    [InlineData("not-an-id")]
    public async Task TheRootAliasAndAnInvalidReferenceTakeTheCallersLock(string reference)
    {
        Assert.Same(_locks.For(Alice), await _locks.ForTreeAsync(_store, Alice, reference, CancellationToken));
    }

    [Fact]
    public async Task AnUnknownItemTakesTheCallersLock()
    {
        Assert.Same(_locks.For(Alice), await _locks.ForTreeAsync(_store, Alice, Guid.CreateVersion7(), CancellationToken));
    }
}
