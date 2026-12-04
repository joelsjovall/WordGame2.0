using WordGame.Api.Errors;

namespace WordGame.Api.Authentication;

// Rejects explicitly foreign browser origins on writes and on realtime stream connects (defense in depth with antiforgery).
internal sealed class SameOriginWriteFilter(IConfiguration configuration) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var request = context.HttpContext.Request;
        var origins = request.Headers.Origin;
        if (origins.Count == 0)
        {
            return await next(context);
        }

        // Render terminates HTTPS before forwarding to Kestrel, so Request.Scheme is HTTP there.
        var sameOrigin = configuration["Public:Origin"] ?? configuration["RENDER_EXTERNAL_URL"]
            ?? $"{request.Scheme}://{request.Host}";
        var allowed = WebSecurity.AllowedOrigins(configuration);
        if (origins.Count != 1 || origins[0] is not { } origin ||
            (!StringComparer.OrdinalIgnoreCase.Equals(origin, sameOrigin) && !allowed.Contains(origin, StringComparer.OrdinalIgnoreCase)))
        {
            return Results.Json(ApiProblems.Create(context.HttpContext, 403, "Requests from this origin are not allowed."),
                statusCode: 403, contentType: "application/problem+json");
        }
        return await next(context);
    }
}
