using System.Net;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using WordGame.Api.Contracts.V1;
using WordGame.Api.Errors;

namespace WordGame.Api.Authentication;

// Cross-cutting browser security (security.md §1, §2, §3, §4, §8, §11).
internal static class WebSecurity
{
    internal const string AntiforgeryHeader = "X-XSRF-TOKEN";
    internal const string AntiforgeryFailure = "Invalid or missing antiforgery token.";
    // No inline scripts, styles or third-party origins are used; realtime uses same-origin SSE.
    internal const string ContentSecurityPolicy = "default-src 'self'; script-src 'self'; style-src 'self'; font-src 'self'; " +
        "connect-src 'self'; img-src 'self' data:; object-src 'none'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";

    internal static string[] AllowedOrigins(IConfiguration configuration) =>
        configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()?.Where(origin => origin.Length > 0).ToArray() ?? [];

    internal static void AddWebSecurity(this WebApplicationBuilder builder)
    {
        var development = builder.Environment.IsDevelopment();
        builder.Services.AddAntiforgery(options =>
        {
            options.HeaderName = AntiforgeryHeader;
            options.Cookie.Name = development ? "wg.af" : "__Host-wg.af";
            options.Cookie.Path = "/";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = development ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
            // frame-ancestors 'none' and X-Frame-Options: DENY are sent for every response below.
            options.SuppressXFrameOptionsHeader = true;
        });

        // Same origin is preferred: CORS middleware runs only when origins are configured (UseConfiguredCors).
        builder.Services.AddCors();
        builder.Services.AddOptions<Microsoft.AspNetCore.Cors.Infrastructure.CorsOptions>().Configure<IConfiguration>((options, configuration) =>
            options.AddDefaultPolicy(policy =>
                policy.WithOrigins(AllowedOrigins(configuration)).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

        // Only configured proxies or networks may supply X-Forwarded-For/Proto; otherwise the headers are ignored.
        builder.Services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            // Only the entry appended by the trusted proxy is used; earlier entries are client-controlled.
            options.ForwardLimit = 1;
            options.KnownProxies.Clear();
            options.KnownIPNetworks.Clear();
            foreach (var proxy in builder.Configuration.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>() ?? [])
            {
                options.KnownProxies.Add(IPAddress.Parse(proxy));
            }
            foreach (var network in builder.Configuration.GetSection("ForwardedHeaders:KnownNetworks").Get<string[]>() ?? [])
            {
                options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
            }
        });
    }

    internal static void UseConfiguredCors(this WebApplication app)
    {
        var origins = AllowedOrigins(app.Configuration);
        // Never a wildcard together with credentials.
        if (origins.Any(origin => origin.Contains('*')))
        {
            throw new InvalidOperationException("Cors:AllowedOrigins must list explicit origins.");
        }
        if (origins.Length > 0)
        {
            app.UseCors();
        }
    }

    internal static bool ForwardedHeadersConfigured(IConfiguration configuration) =>
        (configuration.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>()?.Length ?? 0) > 0
        || (configuration.GetSection("ForwardedHeaders:KnownNetworks").Get<string[]>()?.Length ?? 0) > 0;

    // Render terminates TLS at its edge and only serves the public https origin, so Kestrel sees HTTP. Restore the
    // original scheme so Secure cookies and antiforgery work; forwarded headers from known proxies can do the same.
    internal static void UseHttpsPublicOrigin(this WebApplication app)
    {
        var origin = app.Configuration["Public:Origin"] ?? app.Configuration["RENDER_EXTERNAL_URL"];
        if (!app.Environment.IsProduction() || origin is null || !origin.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }
        app.Use((context, next) =>
        {
            context.Request.Scheme = "https";
            return next(context);
        });
    }

    internal static void UseSecurityHeaders(this WebApplication app)
    {
        var production = app.Environment.IsProduction();
        app.Use(async (context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                headers.XContentTypeOptions = "nosniff";
                headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
                headers.XFrameOptions = "DENY";
                headers.ContentSecurityPolicy = ContentSecurityPolicy;
                // Render terminates TLS and redirects HTTP to HTTPS at its edge, so HSTS is sent explicitly.
                if (production) { headers.StrictTransportSecurity = "max-age=15552000"; }
                // Private API responses are never cached; endpoints that set their own policy keep it.
                if (context.Request.Path.StartsWithSegments("/api") && string.IsNullOrEmpty(headers.CacheControl))
                {
                    headers.CacheControl = "no-store";
                }
                return Task.CompletedTask;
            });
            await next(context);
        });
    }

    // security.md §11: account and auth requests are small JSON documents. Larger bodies are refused before model binding.
    internal const long AuthBodyLimit = 16 * 1024;

    internal static void UseAuthBodyLimit(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            var path = context.Request.Path;
            if (path.StartsWithSegments("/api/v1/accounts") || path.StartsWithSegments("/api/v1/auth") ||
                path.StartsWithSegments("/api/v1/players/me"))
            {
                if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
                { limit.MaxRequestBodySize = AuthBodyLimit; }
                if (context.Request.ContentLength > AuthBodyLimit)
                {
                    await ApiProblems.WriteAsync(context, ApiProblems.Create(context, StatusCodes.Status413PayloadTooLarge,
                        "The request is too large."), context.RequestAborted);
                    return;
                }
            }
            await next(context);
        });
    }

    // Every unsafe /api request needs a token from GET /api/v1/antiforgery, bound to the caller's identity. No exemptions.
    internal static void UseAntiforgeryValidation(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            if (context.Request.Path.StartsWithSegments("/api") && !HttpMethods.IsGet(context.Request.Method)
                && !HttpMethods.IsHead(context.Request.Method) && !HttpMethods.IsOptions(context.Request.Method)
                && !HttpMethods.IsTrace(context.Request.Method))
            {
                try
                {
                    await context.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(context);
                }
                catch (AntiforgeryValidationException)
                {
                    await ApiProblems.WriteAsync(context, ApiProblems.Create(context, StatusCodes.Status400BadRequest, AntiforgeryFailure),
                        context.RequestAborted);
                    return;
                }
            }
            await next(context);
        });
    }

    internal static void MapAntiforgeryEndpoint(this WebApplication app)
    {
        app.MapGet("/api/v1/antiforgery", (HttpContext context, IAntiforgery antiforgery) =>
        {
            var tokens = antiforgery.GetAndStoreTokens(context);
            context.Response.Headers.CacheControl = "no-store";
            return TypedResults.Ok(new AntiforgeryTokenResponse(tokens.RequestToken!));
        }).AllowAnonymous().WithTags("Security").WithName("GetAntiforgeryToken").Produces<AntiforgeryTokenResponse>();
    }
}
