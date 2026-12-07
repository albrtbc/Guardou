using Guardou.Application.Audit;

namespace Guardou.Application.Users;

public sealed class PasswordChanges(IUserAccountStore store, AuditLog audit)
{
    public async Task ChangeAsync(string userId, string currentPassword, string newPassword)
    {
        bool lockedBefore = (await store.FindAsync(userId))?.LockedOut == true;
        UserAccountResult result = await store.ChangePasswordAsync(userId, currentPassword, newPassword);
        if (!result.Succeeded)
        {
            audit.PasswordChangeFailed(userId);
            if (!lockedBefore && await store.FindAsync(userId) is { LockedOut: true } account)
            {
                audit.LockoutStarted(account.Id, account.Username);
            }

            throw new UserAccountRejectedException(result.Errors);
        }

        audit.PasswordChanged(userId);
    }
}
