using Guardou.Application.Audit;
using Guardou.Application.Files;
using Guardou.Application.Previews;
using Guardou.Application.Quotas;
using Guardou.Application.Spaces;
using Guardou.Domain.Spaces;

namespace Guardou.Application.Users;

public sealed class UserAccounts
{
    private readonly IUserAccountStore _store;
    private readonly IBlobCatalog _catalog;
    private readonly IBlobStore _blobs;
    private readonly IPreviewCache _previews;
    private readonly IProfilePictureStore _pictures;
    private readonly AuditLog _audit;
    private readonly QuotaWarnings _quotas;
    private readonly ISpaceStore _spaces;
    private readonly SpaceRemover _spaceRemover;

    internal UserAccounts(
        IUserAccountStore store,
        IBlobCatalog catalog,
        IBlobStore blobs,
        IPreviewCache previews,
        IProfilePictureStore pictures,
        AuditLog audit,
        QuotaWarnings quotas,
        ISpaceStore spaces,
        SpaceRemover spaceRemover)
    {
        _store = store;
        _catalog = catalog;
        _blobs = blobs;
        _previews = previews;
        _pictures = pictures;
        _audit = audit;
        _quotas = quotas;
        _spaces = spaces;
        _spaceRemover = spaceRemover;
    }

    public async Task<IReadOnlyList<UserAccount>> ListAsync()
    {
        IReadOnlyList<UserAccount> accounts = await _store.ListAsync();
        return accounts.OrderBy(account => account.Username, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public async Task<UserAccount> GetAsync(string id)
    {
        return await _store.FindAsync(id) ?? throw new UserNotFoundException(id);
    }

    public async Task<UserAccount> CreateAsync(UserProfile profile, UserSecurity security)
    {
        if (security.Password is null)
        {
            throw Rejected(UserAccountErrorCodes.PasswordRequired, "A password is required to create a user.");
        }

        Ensure(await _store.CreateAsync(profile, security.Password));
        UserAccount account = await _store.FindByUsernameAsync(profile.Username)
            ?? throw new InvalidOperationException($"The user '{profile.Username}' was not created.");
        await ApplyAsync(account.Id, security);
        _audit.UserCreated(account.Id, account.Username, account.IsAdmin);
        return await GetAsync(account.Id);
    }

    public async Task<UserAccount> UpdateAsync(string id, UserProfile profile, UserSecurity security)
    {
        UserAccount account = await GetAsync(id);
        if (account.IsAdmin && !profile.IsAdmin && await IsLastAdministratorAsync())
        {
            throw Rejected(UserAccountErrorCodes.LastAdministrator, "The last admin cannot become a user.");
        }

        if (security.PasswordChangeRequired && !account.HasPassword && security.Password is null)
        {
            throw Rejected(UserAccountErrorCodes.PasswordChangeWithoutPassword, "A user without a password cannot be required to change it.");
        }

        Ensure(await _store.UpdateAsync(id, profile, security.Password));
        await ApplyAsync(id, security);
        await _quotas.LimitChangedAsync(id, account.QuotaBytes, CancellationToken.None);
        _audit.UserUpdated(id, passwordChanged: security.Password is not null);
        if (account.IsAdmin != profile.IsAdmin)
        {
            _audit.UserRoleChanged(id, profile.IsAdmin);
        }

        return await GetAsync(id);
    }

    public async Task<UserAccount> UnlockAsync(string id)
    {
        UserAccount account = await GetAsync(id);
        await _store.UnlockAsync(account.Id);
        _audit.UserUnlocked(account.Id);
        return await GetAsync(id);
    }

    public async Task DeleteAsync(string actorId, string id, CancellationToken cancellationToken)
    {
        UserAccount account = await GetAsync(id);
        if (account.Id == actorId)
        {
            throw Rejected(UserAccountErrorCodes.SelfDeletion, "You cannot delete your own user.");
        }

        foreach (Space space in await _spaces.OwnedByAsync(account.Id, cancellationToken))
        {
            await _spaceRemover.RemoveAsync(space, cancellationToken);
        }

        IReadOnlyList<string> keys = await _catalog.KeysAsync(account.Id, cancellationToken);
        await _store.DeleteAsync(account.Id);
        foreach (string key in keys)
        {
            _blobs.Delete(key);
        }

        _previews.DeleteOwner(account.Id);
        _pictures.Delete(account.Id);
        _audit.UserDeleted(account.Id, account.Username);
    }

    public async Task<UserAccount> RemoveLoginAsync(string id, string provider)
    {
        UserAccount account = await GetAsync(id);
        if (await _store.RemoveLoginAsync(account.Id, provider))
        {
            _audit.UserLoginRemoved(account.Id, provider);
        }

        return await GetAsync(id);
    }

    private async Task ApplyAsync(string id, UserSecurity security)
    {
        await _store.SetQuotaAsync(id, security.QuotaBytes);
        await _store.SetPasswordChangeRequiredAsync(id, security.PasswordChangeRequired);
    }

    private async Task<bool> IsLastAdministratorAsync()
    {
        IReadOnlyList<UserAccount> accounts = await _store.ListAsync();
        return accounts.Count(account => account.IsAdmin) == 1;
    }

    private static void Ensure(UserAccountResult result)
    {
        if (!result.Succeeded)
        {
            throw new UserAccountRejectedException(result.Errors);
        }
    }

    private static UserAccountRejectedException Rejected(string code, string description)
    {
        return new UserAccountRejectedException([new UserAccountError(code, description)]);
    }
}
