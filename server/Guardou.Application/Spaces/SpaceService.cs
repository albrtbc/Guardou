using Guardou.Application.Audit;
using Guardou.Application.Chat;
using Guardou.Application.Files;
using Guardou.Application.Persistence;
using Guardou.Application.Realtime;
using Guardou.Application.Uploads;
using Guardou.Application.Users;
using Guardou.Domain.Files;
using Guardou.Domain.Spaces;

namespace Guardou.Application.Spaces;

public sealed class SpaceService
{
    private readonly ISpaceStore _spaces;
    private readonly IItemStore _items;
    private readonly IChatStore _chat;
    private readonly IUserDirectory _users;
    private readonly ItemEntryFactory _entries;
    private readonly SpaceAccess _access;
    private readonly SpaceRemover _remover;
    private readonly SpaceKeys _keys;
    private readonly SpaceKeyRing _ring;
    private readonly IRealtimeEvents _events;
    private readonly IWriteTransactions _transactions;
    private readonly UploadCleanup _uploads;
    private readonly AuditLog _audit;
    private readonly TimeProvider _time;

    internal SpaceService(
        ISpaceStore spaces,
        IItemStore items,
        IChatStore chat,
        IUserDirectory users,
        ItemEntryFactory entries,
        SpaceAccess access,
        SpaceRemover remover,
        SpaceKeys keys,
        SpaceKeyRing ring,
        IRealtimeEvents events,
        IWriteTransactions transactions,
        UploadCleanup uploads,
        AuditLog audit,
        TimeProvider time)
    {
        _spaces = spaces;
        _items = items;
        _chat = chat;
        _users = users;
        _entries = entries;
        _access = access;
        _remover = remover;
        _keys = keys;
        _ring = ring;
        _events = events;
        _transactions = transactions;
        _uploads = uploads;
        _audit = audit;
        _time = time;
    }

    public async Task<IReadOnlyList<SpaceEntry>> ListAsync(string userId, CancellationToken cancellationToken)
    {
        return await EntriesAsync(await _spaces.OfUserAsync(userId, cancellationToken), userId, cancellationToken);
    }

    public async Task<SpaceEntry> GetAsync(string userId, string id, CancellationToken cancellationToken)
    {
        return await EntryAsync(await _access.FindMemberSpaceAsync(userId, id, cancellationToken), userId, cancellationToken);
    }

    public async Task<SpaceEntry> CreateAsync(string userId, SpaceLook look, string? passphrase, CancellationToken cancellationToken)
    {
        DateTimeOffset now = _time.GetUtcNow();
        SealedKey? sealedKey = passphrase is null ? null : _keys.Create(passphrase);
        Space space = Space.Create(Valid(look), userId, now, sealedKey?.Envelope);
        await _transactions.RunAsync(
            async () =>
            {
                _spaces.Add(space);
                await _spaces.SaveAsync(cancellationToken);
                _items.Add(Item.CreateRoot(space.Id, userId, now));
                await _items.SaveAsync(cancellationToken);
                return space;
            },
            cancellationToken);
        _audit.SpaceCreated(space.Id);
        if (sealedKey is not null)
        {
            _access.Unlock(userId, space.Id, sealedKey.Key);
        }

        return await ChangedAsync(space, space.UserIds(), userId, cancellationToken);
    }

    public async Task<SpaceEntry> UpdateAsync(string userId, string id, SpaceLook look, CancellationToken cancellationToken)
    {
        Space space = await _access.FindOwnedAsync(userId, id, cancellationToken);
        space.Change(Valid(look));
        await _spaces.SaveAsync(cancellationToken);
        return await ChangedAsync(space, space.UserIds(), userId, cancellationToken);
    }

    public async Task DeleteAsync(string userId, string id, CancellationToken cancellationToken)
    {
        await _remover.RemoveAsync(await _access.FindOwnedAsync(userId, id, cancellationToken), cancellationToken);
    }

    public async Task<SpaceEntry> AddMemberAsync(string userId, string id, string memberId, CancellationToken cancellationToken)
    {
        Space space = await _access.FindOwnedAsync(userId, id, cancellationToken);
        if ((await _users.FindAsync([memberId], cancellationToken)).Count == 0)
        {
            throw new UserNotFoundException(memberId);
        }

        if (space.IsOwner(memberId))
        {
            throw new InvalidSpaceRequestException("The owner is already in the space.");
        }

        bool added = !space.HasAccess(memberId);
        space.AddMember(memberId, _time.GetUtcNow());
        await _spaces.SaveAsync(cancellationToken);
        if (added)
        {
            _audit.SpaceMemberAdded(space.Id, memberId);
        }

        return await ChangedAsync(space, space.UserIds(), userId, cancellationToken);
    }

    public async Task RemoveMemberAsync(string userId, string id, string memberId, CancellationToken cancellationToken)
    {
        Space space = await _access.FindMemberSpaceAsync(userId, id, cancellationToken);
        if (memberId != userId && !space.IsOwner(userId))
        {
            throw new SpaceForbiddenException();
        }

        if (space.IsOwner(memberId))
        {
            throw new InvalidSpaceRequestException("The owner cannot leave the space. Delete the space.");
        }

        IReadOnlyList<string> userIds = space.UserIds();
        bool removed = space.IsMember(memberId);
        space.RemoveMember(memberId);
        await _spaces.SaveAsync(cancellationToken);
        _ring.Lock(memberId, space.Id);
        if (removed)
        {
            _audit.SpaceMemberRemoved(space.Id, memberId);
            await _uploads.RemoveIntoTreeAsync(space.Id, memberId, cancellationToken);
        }

        await SpaceEvents.ChangedAsync(_events, userIds, cancellationToken);
    }

    private async Task<SpaceEntry> ChangedAsync(
        Space space,
        IReadOnlyList<string> userIds,
        string userId,
        CancellationToken cancellationToken)
    {
        await SpaceEvents.ChangedAsync(_events, userIds, cancellationToken);
        return await EntryAsync(space, userId, cancellationToken);
    }

    private async Task<SpaceEntry> EntryAsync(Space space, string userId, CancellationToken cancellationToken)
    {
        return (await EntriesAsync([space], userId, cancellationToken)).Single();
    }

    private async Task<IReadOnlyList<SpaceEntry>> EntriesAsync(
        IReadOnlyList<Space> spaces,
        string userId,
        CancellationToken cancellationToken)
    {
        List<string> spaceIds = spaces.Select(space => space.Id).ToList();
        IReadOnlyList<Item> rootItems = await _items.RootsOfAsync(spaceIds, cancellationToken);
        Dictionary<string, ItemEntry> entries = (await _entries.CreateAsync(rootItems, userId, cancellationToken)).ToDictionary(entry => entry.Id);
        Dictionary<string, ItemEntry> roots = rootItems.ToDictionary(root => root.OwnerId, root => entries[ItemId.Format(root.Id)]);
        IReadOnlyDictionary<string, int> trashed = await _items.TrashedCountsAsync(spaceIds, cancellationToken);
        IReadOnlyDictionary<string, int> unread = await _chat.UnreadCountsAsync(userId, spaceIds, cancellationToken);
        List<string> userIds = spaces.SelectMany(space => space.UserIds()).Distinct().ToList();
        Dictionary<string, UserSummary> users = (await _users.FindAsync(userIds, cancellationToken)).ToDictionary(user => user.Id);
        return spaces
            .Where(space => roots.ContainsKey(space.Id))
            .OrderBy(space => space.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(space => new SpaceEntry(
                space.Id,
                space.Name,
                space.Icon,
                space.Color,
                space.IsEncrypted,
                space.IsEncrypted && !_access.IsUnlocked(userId, space.Id),
                roots[space.Id],
                users[space.OwnerId],
                space.Members
                    .Select(member => users[member.UserId])
                    .OrderBy(user => user.DisplayName, StringComparer.CurrentCultureIgnoreCase)
                    .ToList(),
                space.IsOwner(userId),
                trashed.GetValueOrDefault(space.Id),
                unread.GetValueOrDefault(space.Id)))
            .ToList();
    }

    private static SpaceLook Valid(SpaceLook look)
    {
        string name = SpaceNameRule.TryNormalize(look.Name)
            ?? throw new InvalidSpaceRequestException($"The space name must have 1 to {SpaceNameRule.MaximumLength} characters.");
        if (!SpaceIcons.IsValid(look.Icon))
        {
            throw new InvalidSpaceRequestException($"The icon '{look.Icon}' is not valid.");
        }

        if (!SpaceColors.IsValid(look.Color))
        {
            throw new InvalidSpaceRequestException($"The color '{look.Color}' is not valid.");
        }

        return look with { Name = name };
    }
}
