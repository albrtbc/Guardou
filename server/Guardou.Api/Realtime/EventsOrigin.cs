using Guardou.Application.Settings;
using Guardou.Domain.Settings;

namespace Guardou.Api.Realtime;

internal static class EventsOrigin
{
    public static IApplicationBuilder UseEventsOrigin(this IApplicationBuilder app)
    {
        return app.Use(async (context, next) =>
        {
            if (context.Request.Path.StartsWithSegments(EventsHub.Path) && !await IsAllowedAsync(context))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }

            await next(context);
        });
    }

    private static async Task<bool> IsAllowedAsync(HttpContext context)
    {
        string? origin = context.Request.Headers.Origin;
        if (string.IsNullOrEmpty(origin))
        {
            return true;
        }

        if (!Uri.TryCreate(origin, UriKind.Absolute, out Uri? source))
        {
            return false;
        }

        if (IsAuthorityOf(source, context.Request.Host.Value))
        {
            return true;
        }

        ServerSettings settings = await context.RequestServices.GetRequiredService<EffectiveSettings<ServerSettings>>()
            .GetAsync(context.RequestAborted);
        return Uri.TryCreate(settings.ExternalUrl, UriKind.Absolute, out Uri? external) && IsAuthorityOf(source, external.Authority);
    }

    private static bool IsAuthorityOf(Uri origin, string? authority)
    {
        return string.Equals(origin.Authority, authority, StringComparison.OrdinalIgnoreCase);
    }
}
