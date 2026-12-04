using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace WordGame.Api.Tests.Fixtures;

// Test-only: supplies a valid antiforgery token for unsafe requests that do not send one, so functional tests keep
// exercising endpoints. The production validation still runs. CSRF tests send OptOutHeader to see the real behavior.
internal sealed class TestAntiforgeryStartupFilter : IStartupFilter
{
    internal const string OptOutHeader = "X-Test-Without-Antiforgery";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use(async (context, nextMiddleware) =>
        {
            var request = context.Request;
            if (request.Path.StartsWithSegments("/api") && !HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method)
                && !HttpMethods.IsOptions(request.Method) && !request.Headers.ContainsKey("X-XSRF-TOKEN")
                && !request.Headers.ContainsKey(OptOutHeader))
            {
                var authentication = await context.AuthenticateAsync();
                // Tokens are generated on a separate context so the real request's antiforgery state stays untouched.
                var generator = new DefaultHttpContext { RequestServices = context.RequestServices };
                generator.Request.Scheme = "https";
                if (authentication.Succeeded) { generator.User = authentication.Principal!; }
                var tokens = context.RequestServices.GetRequiredService<IAntiforgery>().GetTokens(generator);
                if (tokens.CookieToken is { } cookieToken)
                {
                    var name = context.RequestServices.GetRequiredService<IOptions<AntiforgeryOptions>>().Value.Cookie.Name;
                    var existing = request.Headers.Cookie.ToString();
                    request.Headers.Cookie = string.IsNullOrEmpty(existing) ? $"{name}={cookieToken}" : $"{existing}; {name}={cookieToken}";
                    context.Features.Set<IRequestCookiesFeature>(new RequestCookiesFeature(context.Features));
                }
                request.Headers["X-XSRF-TOKEN"] = tokens.RequestToken;
            }
            await nextMiddleware(context);
        });
        next(app);
    };
}
