using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Guardou.Infrastructure.Identity;

public static class TokenSessionValidation
{
    public static IApplicationBuilder UseTokenSessionValidation(this IApplicationBuilder app)
    {
        return app.Use(ValidateAsync);
    }

    public static async Task<bool> IsCurrentAsync(IServiceProvider services, ClaimsPrincipal principal)
    {
        SignInManager<ApplicationUser> signInManager = services.GetRequiredService<SignInManager<ApplicationUser>>();
        return await signInManager.ValidateSecurityStampAsync(principal) is not null;
    }

    private static async Task ValidateAsync(HttpContext context, RequestDelegate next)
    {
        if (SessionSchemes.UsesBearer(context.Request) && context.User.Identity?.IsAuthenticated == true)
        {
            AuthenticationProperties? properties = context.Features.Get<IAuthenticateResultFeature>()?.AuthenticateResult?.Properties;
            SignInManager<ApplicationUser> signInManager = context.RequestServices.GetRequiredService<SignInManager<ApplicationUser>>();
            ApplicationUser? user = await signInManager.ValidateSecurityStampAsync(context.User);
            context.User = user is null ? new ClaimsPrincipal(new ClaimsIdentity()) : await signInManager.CreateUserPrincipalAsync(user);
            if (user is not null && properties is not null && context.Features.Get<IAuthenticateResultFeature>() is { } result)
            {
                result.AuthenticateResult = AuthenticateResult.Success(new AuthenticationTicket(context.User, properties, IdentityConstants.BearerScheme));
            }
        }

        await next(context);
    }
}
