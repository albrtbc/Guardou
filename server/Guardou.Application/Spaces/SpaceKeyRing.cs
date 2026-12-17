using System.Collections.Concurrent;
using Guardou.Domain.Files;
using Microsoft.Extensions.Options;

namespace Guardou.Application.Spaces;

public sealed class SpaceKeyRing
{
    private readonly ConcurrentDictionary<Holder, UnlockedKey> _keys = new();
    private readonly IOptions<EncryptedSpaceLimits> _limits;
    private readonly TimeProvider _time;

    internal SpaceKeyRing(IOptions<EncryptedSpaceLimits> limits, TimeProvider time)
    {
        _limits = limits;
        _time = time;
    }

    internal void Unlock(string userId, string spaceId, ContentKey key, string stamp)
    {
        _keys[new Holder(userId, spaceId)] = new UnlockedKey(key, stamp, _time.GetUtcNow());
    }

    internal bool IsUnlocked(string userId, string spaceId, string? stamp)
    {
        return ForSession(new Holder(userId, spaceId), stamp) is not null;
    }

    internal bool Use(string userId, string spaceId, string? stamp)
    {
        Holder holder = new(userId, spaceId);
        if (ForSession(holder, stamp) is not { } unlocked)
        {
            return false;
        }

        return _keys.TryUpdate(holder, unlocked with { LastUse = _time.GetUtcNow() }, unlocked)
            || ForSession(holder, stamp) is not null;
    }

    public ContentKey? Find(string spaceId)
    {
        return _keys.Keys
            .Where(holder => holder.SpaceId == spaceId)
            .Select(Active)
            .FirstOrDefault(unlocked => unlocked is not null)?.Key;
    }

    internal void Lock(string userId, string spaceId)
    {
        _keys.TryRemove(new Holder(userId, spaceId), out _);
    }

    public void LockUser(string userId)
    {
        RemoveWhere(holder => holder.UserId == userId);
    }

    internal void Forget(string spaceId)
    {
        RemoveWhere(holder => holder.SpaceId == spaceId);
    }

    private UnlockedKey? ForSession(Holder holder, string? stamp)
    {
        if (stamp is null || Active(holder) is not { } unlocked)
        {
            return null;
        }

        if (unlocked.Stamp == stamp)
        {
            return unlocked;
        }

        _keys.TryRemove(KeyValuePair.Create(holder, unlocked));
        return null;
    }

    private UnlockedKey? Active(Holder holder)
    {
        if (!_keys.TryGetValue(holder, out UnlockedKey? unlocked))
        {
            return null;
        }

        if (_time.GetUtcNow() - unlocked.LastUse < TimeSpan.FromMinutes(_limits.Value.IdleMinutes))
        {
            return unlocked;
        }

        _keys.TryRemove(KeyValuePair.Create(holder, unlocked));
        return null;
    }

    private void RemoveWhere(Func<Holder, bool> predicate)
    {
        foreach (Holder holder in _keys.Keys.Where(predicate))
        {
            _keys.TryRemove(holder, out _);
        }
    }

    private sealed record Holder(string UserId, string SpaceId);

    private sealed record UnlockedKey(ContentKey Key, string Stamp, DateTimeOffset LastUse);
}
