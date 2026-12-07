using Guardou.Application.Audit;
using Guardou.Application.Files;
using Guardou.Application.Previews;
using Guardou.Application.Quotas;

namespace Guardou.Application.Users;

public sealed class UserAccounts(
    IUserAccountStore store,
    IItemStore items,
    IBlobStore blobs,
    IPreviewCache previews,
    IProfilePictureStore pictures,
    AuditLog audit,
    QuotaWarnings quotas)
{
    public async Task<IReadOnlyList<UserAccount>> ListAsync()
    {
        IReadOnlyList<UserAccount> accounts = await store.ListAsync();
        return accounts.OrderBy(account => account.Username, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public async Task<UserAccount> GetAsync(string id)
    {
        return await store.FindAsync(id) ?? throw new UserNotFoundException(id);
    }

    public async Task<UserAccount> CreateAsync(UserProfile profile, UserSecurity security)
    {
        if (security.Password is null)
        {
            throw Rejected(UserAccountErrorCodes.PasswordRequired, "A password is required to create a user.");
        }

        Ensure(await store.CreateAsync(profile, security.Password));
        UserAccount account = await store.FindByUsernameAsync(profile.Username)
            ?? throw new InvalidOperationException($"The user '{profile.Username}' was not created.");
        await ApplyAsync(account.Id, security);
        audit.UserCreated(account.Id, account.Username, account.IsAdmin);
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

        Ensure(await store.UpdateAsync(id, profile, security.Password));
        await ApplyAsync(id, security);
        await quotas.LimitChangedAsync(id, account.QuotaBytes, CancellationToken.None);
        audit.UserUpdated(id, passwordChanged: security.Password is not null);
        if (account.IsAdmin != profile.IsAdmin)
        {
            audit.UserRoleChanged(id, profile.IsAdmin);
        }

        return await GetAsync(id);
    }

    public async Task<UserAccount> UnlockAsync(string id)
    {
        UserAccount account = await GetAsync(id);
        await store.UnlockAsync(account.Id);
        audit.UserUnlocked(account.Id);
        return await GetAsync(id);
    }

    public async Task DeleteAsync(string actorId, string id, CancellationToken cancellationToken)
    {
        UserAccount account = await GetAsync(id);
        if (account.Id == actorId)
        {
            throw Rejected(UserAccountErrorCodes.SelfDeletion, "You cannot delete your own user.");
        }

        IReadOnlyList<string> keys = await items.StorageKeysAsync(account.Id, cancellationToken);
        await store.DeleteAsync(account.Id);
        foreach (string key in keys)
        {
            blobs.Delete(key);
        }

        previews.DeleteOwner(account.Id);
        pictures.Delete(account.Id);
        audit.UserDeleted(account.Id, account.Username);
    }

    public async Task<UserAccount> RemoveLoginAsync(string id, string provider)
    {
        UserAccount account = await GetAsync(id);
        if (await store.RemoveLoginAsync(account.Id, provider))
        {
            audit.UserLoginRemoved(account.Id, provider);
        }

        return await GetAsync(id);
    }

    private async Task ApplyAsync(string id, UserSecurity security)
    {
        await store.SetQuotaAsync(id, security.QuotaBytes);
        await store.SetPasswordChangeRequiredAsync(id, security.PasswordChangeRequired);
    }

    private async Task<bool> IsLastAdministratorAsync()
    {
        IReadOnlyList<UserAccount> accounts = await store.ListAsync();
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
