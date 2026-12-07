using Guardou.Application.Audit;

namespace Guardou.Application.Users;

public sealed class PasswordChanges(IUserAccountStore store, AuditLog audit)
{
    public async Task ChangeAsync(string userId, string currentPassword, string newPassword)
    {
        UserAccountResult result = await store.ChangePasswordAsync(userId, currentPassword, newPassword);
        if (!result.Succeeded)
        {
            audit.PasswordChangeFailed(userId);
            throw new UserAccountRejectedException(result.Errors);
        }

        audit.PasswordChanged(userId);
    }
}
