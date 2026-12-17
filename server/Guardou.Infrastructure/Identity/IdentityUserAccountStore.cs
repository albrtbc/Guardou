using System.Security.Claims;
using Guardou.Application.Spaces;
using Guardou.Application.Users;
using Guardou.Domain.Files;
using Guardou.Domain.Users;
using Guardou.Infrastructure.Indexing;
using Guardou.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Guardou.Infrastructure.Identity;

internal sealed class IdentityUserAccountStore(
    UserManager<ApplicationUser> userManager,
    AppDbContext context,
    ItemIndexWriter index,
    IProfilePictureStore pictures,
    SpaceKeyRing ring,
    TimeProvider time)
    : IUserAccountStore
{
    private const string SignedUpClaimType = "guardou:signed_up";

    public Task<bool> AnyUserAsync()
    {
        return userManager.Users.AnyAsync();
    }

    public async Task<IReadOnlyList<UserAccount>> ListAsync()
    {
        IList<ApplicationUser> administrators = await userManager.GetUsersInRoleAsync(Roles.Admin);
        HashSet<string> administratorIds = administrators.Select(user => user.Id).ToHashSet();
        ILookup<string, string> logins = (await context.UserLogins
                .Select(login => new { login.UserId, login.LoginProvider })
                .ToListAsync())
            .ToLookup(login => login.UserId, login => login.LoginProvider);
        List<ApplicationUser> users = await userManager.Users.ToListAsync();
        return users.Select(user => ToAccount(user, administratorIds.Contains(user.Id), logins[user.Id].ToList())).ToList();
    }

    public async Task<UserAccount?> FindAsync(string id)
    {
        return await ToAccountAsync(await userManager.FindByIdAsync(id));
    }

    public async Task<UserAccount?> FindByUsernameAsync(string username)
    {
        return await ToAccountAsync(await userManager.FindByNameAsync(username));
    }

    public async Task<UserAccount?> FindByEmailAsync(string email)
    {
        return await ToAccountAsync(await userManager.FindByEmailAsync(email));
    }

    public async Task<UserAccount?> FindByLoginAsync(string provider, string key)
    {
        return await ToAccountAsync(await userManager.FindByLoginAsync(provider, key));
    }

    public Task<UserAccountResult> CreateAsync(UserProfile profile, string password)
    {
        return CreateAsync(profile, user => userManager.CreateAsync(user, password));
    }

    public Task<UserAccountResult> CreateExternalAsync(UserProfile profile, string provider, string key)
    {
        return CreateAsync(profile, async user =>
        {
            IdentityResult created = await userManager.CreateAsync(user);
            return created.Succeeded ? await userManager.AddLoginAsync(user, LoginOf(provider, key)) : created;
        });
    }

    public Task<UserAccountResult> CreateSignedUpAsync(UserProfile profile, string password)
    {
        return CreateAsync(profile, async user =>
        {
            IdentityResult created = await userManager.CreateAsync(user, password);
            return created.Succeeded ? await userManager.AddClaimAsync(user, new Claim(SignedUpClaimType, bool.TrueString)) : created;
        });
    }

    public async Task<bool> IsSignedUpAsync(string id)
    {
        return await userManager.FindByIdAsync(id) is { } user
            && (await userManager.GetClaimsAsync(user)).Any(claim => claim.Type == SignedUpClaimType);
    }

    public async Task<UserAccountResult> UpdateAsync(string id, UserProfile profile, string? password)
    {
        ApplicationUser? user = await userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound(id);
        }

        await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync();
        UserAccountResult result = await ApplyAsync(user, profile, password);
        if (result.Succeeded)
        {
            await transaction.CommitAsync();
            ring.LockUser(id);
        }

        return result;
    }

    public async Task<UserAccountResult> AddLoginAsync(string id, string provider, string key)
    {
        ApplicationUser? user = await userManager.FindByIdAsync(id);
        return user is null ? NotFound(id) : ToResult(await userManager.AddLoginAsync(user, LoginOf(provider, key)));
    }

    public async Task SetQuotaAsync(string id, long? quotaBytes)
    {
        await context.Users
            .Where(user => user.Id == id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(user => user.QuotaBytes, quotaBytes));
        if (context.Users.Local.FirstOrDefault(user => user.Id == id) is { } tracked)
        {
            await context.Entry(tracked).ReloadAsync();
        }
    }

    public async Task SetPasswordChangeRequiredAsync(string id, bool required)
    {
        if (await userManager.FindByIdAsync(id) is { } user && user.PasswordChangeRequired != required)
        {
            user.PasswordChangeRequired = required;
            await userManager.UpdateAsync(user);
        }
    }

    public async Task<UserAccountResult> ChangePasswordAsync(string id, string currentPassword, string newPassword)
    {
        ApplicationUser? user = await userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound(id);
        }

        if (!user.LockoutEnabled)
        {
            await userManager.SetLockoutEnabledAsync(user, enabled: true);
        }

        if (await userManager.IsLockedOutAsync(user))
        {
            return ToResult(IdentityResult.Failed(userManager.ErrorDescriber.PasswordMismatch()));
        }

        bool required = user.PasswordChangeRequired;
        user.PasswordChangeRequired = false;
        IdentityResult result = await userManager.ChangePasswordAsync(user, currentPassword, newPassword);
        if (result.Succeeded)
        {
            ring.LockUser(id);
            await userManager.ResetAccessFailedCountAsync(user);
        }
        else
        {
            user.PasswordChangeRequired = required;
            if (result.Errors.Any(error => error.Code == nameof(IdentityErrorDescriber.PasswordMismatch)))
            {
                await userManager.AccessFailedAsync(user);
            }
        }

        return ToResult(result);
    }

    public async Task UnlockAsync(string id)
    {
        if (await userManager.FindByIdAsync(id) is { } user)
        {
            await userManager.SetLockoutEndDateAsync(user, lockoutEnd: null);
            await userManager.ResetAccessFailedCountAsync(user);
        }
    }

    public async Task<bool> RemoveLoginAsync(string id, string provider)
    {
        if (await userManager.FindByIdAsync(id) is not { } user)
        {
            return false;
        }

        bool removed = false;
        foreach (UserLoginInfo login in (await userManager.GetLoginsAsync(user)).Where(login => login.LoginProvider == provider))
        {
            if ((await userManager.RemoveLoginAsync(user, login.LoginProvider, login.ProviderKey)).Succeeded)
            {
                ring.LockUser(id);
                removed = true;
            }
        }

        return removed;
    }

    public async Task DeleteAsync(string id)
    {
        if (await userManager.FindByIdAsync(id) is { } user)
        {
            await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync();
            await context.Set<Item>().Where(item => item.OwnerId == id).ExecuteDeleteAsync();
            await context.Set<Blob>().Where(blob => blob.OwnerId == id).ExecuteDeleteAsync();
            await userManager.DeleteAsync(user);
            await transaction.CommitAsync();
            ring.LockUser(id);
            await index.RemoveOwnerAsync(id, CancellationToken.None);
        }
    }

    private async Task<UserAccountResult> CreateAsync(UserProfile profile, Func<ApplicationUser, Task<IdentityResult>> create)
    {
        await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync();
        ApplicationUser user = new()
        {
            UserName = profile.Username,
            DisplayName = DisplayNameRule.Normalize(profile.DisplayName),
            Email = profile.Email,
        };
        UserAccountResult result = ToResult(await create(user));
        if (result.Succeeded && profile.IsAdmin)
        {
            result = ToResult(await userManager.AddToRoleAsync(user, Roles.Admin));
        }

        if (!result.Succeeded)
        {
            return result;
        }

        context.Set<Item>().Add(Item.CreateRoot(user.Id, user.Id, time.GetUtcNow()));
        await index.SaveAsync(CancellationToken.None);
        await transaction.CommitAsync();
        return result;
    }

    private async Task<UserAccountResult> ApplyAsync(ApplicationUser user, UserProfile profile, string? password)
    {
        if (password is not null)
        {
            UserAccountResult validation = await ValidatePasswordAsync(user, password);
            if (!validation.Succeeded)
            {
                return validation;
            }

            user.PasswordHash = userManager.PasswordHasher.HashPassword(user, password);
        }

        user.UserName = profile.Username;
        user.DisplayName = DisplayNameRule.Normalize(profile.DisplayName);
        user.Email = profile.Email;
        UserAccountResult result = await SetAdministratorAsync(user, profile.IsAdmin);
        return result.Succeeded ? ToResult(await userManager.UpdateSecurityStampAsync(user)) : result;
    }

    private async Task<UserAccountResult> SetAdministratorAsync(ApplicationUser user, bool administrator)
    {
        bool current = await userManager.IsInRoleAsync(user, Roles.Admin);
        if (current == administrator)
        {
            return UserAccountResult.Success;
        }

        return ToResult(administrator
            ? await userManager.AddToRoleAsync(user, Roles.Admin)
            : await userManager.RemoveFromRoleAsync(user, Roles.Admin));
    }

    private async Task<UserAccountResult> ValidatePasswordAsync(ApplicationUser user, string password)
    {
        List<UserAccountError> errors = [];
        foreach (IPasswordValidator<ApplicationUser> validator in userManager.PasswordValidators)
        {
            IdentityResult result = await validator.ValidateAsync(userManager, user, password);
            errors.AddRange(result.Errors.Select(ToError));
        }

        return new UserAccountResult(errors);
    }

    private async Task<UserAccount?> ToAccountAsync(ApplicationUser? user)
    {
        if (user is null)
        {
            return null;
        }

        IList<UserLoginInfo> logins = await userManager.GetLoginsAsync(user);
        return ToAccount(user, await userManager.IsInRoleAsync(user, Roles.Admin), logins.Select(login => login.LoginProvider).ToList());
    }

    private UserAccount ToAccount(ApplicationUser user, bool administrator, IReadOnlyList<string> logins)
    {
        return new UserAccount(
            user.Id,
            user.UserName ?? string.Empty,
            user.DisplayName,
            user.Email ?? string.Empty,
            administrator,
            pictures.Contains(user.Id),
            logins.Distinct().ToList(),
            user.QuotaBytes,
            user.PasswordHash is not null,
            user.PasswordChangeRequired,
            user.LockoutEnd > time.GetUtcNow());
    }

    private static UserLoginInfo LoginOf(string provider, string key)
    {
        return new UserLoginInfo(provider, key, provider);
    }

    private static UserAccountResult NotFound(string id)
    {
        return UserAccountResult.Failure(UserAccountErrorCodes.UserNotFound, $"The user '{id}' does not exist.");
    }

    private static UserAccountResult ToResult(IdentityResult result)
    {
        return new UserAccountResult(result.Errors.Select(ToError).ToList());
    }

    private static UserAccountError ToError(IdentityError error)
    {
        return new UserAccountError(error.Code, error.Description);
    }
}
