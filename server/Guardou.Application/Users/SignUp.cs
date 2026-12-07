using Guardou.Application.Audit;
using Guardou.Application.Settings;
using Guardou.Domain.Authentication;
using Guardou.Domain.Settings;

namespace Guardou.Application.Users;

public sealed class SignUp(
    IUserAccountStore store,
    EffectiveSettings<ServerSettings> server,
    EffectiveSettings<OidcSettings> oidc,
    AuditLog audit)
{
    public async Task<bool> IsOpenAsync(CancellationToken cancellationToken)
    {
        return (await server.GetAsync(cancellationToken)).Signup
            && !(await oidc.GetAsync(cancellationToken)).IsConfigured
            && await store.AnyUserAsync();
    }

    public async Task<RegistrationResult> RegisterAsync(UserProfile profile, string password, CancellationToken cancellationToken)
    {
        if (!await IsOpenAsync(cancellationToken))
        {
            return RegistrationResult.Closed;
        }

        UserAccountResult result = await store.CreateSignedUpAsync(profile with { IsAdmin = false }, password);
        if (!result.Succeeded)
        {
            return RegistrationResult.Rejected(result.Errors.Select(error => error.Description).ToList());
        }

        if (await store.FindByUsernameAsync(profile.Username) is { } account)
        {
            audit.SignedUp(account.Id, account.Username);
        }

        return RegistrationResult.Registered;
    }
}
