using System.Security.Claims;
using Guardou.Application.Spaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Guardou.Infrastructure.Identity;

internal sealed class SpaceSession(IHttpContextAccessor accessor, IOptions<IdentityOptions> options) : ISpaceSession
{
    public string? StampFor(string userId)
    {
        ClaimsPrincipal? principal = accessor.HttpContext?.User;
        ClaimsIdentityOptions claims = options.Value.ClaimsIdentity;
        return principal?.Identity?.IsAuthenticated == true && principal.FindFirstValue(claims.UserIdClaimType) == userId
            ? principal.FindFirstValue(claims.SecurityStampClaimType)
            : null;
    }
}
