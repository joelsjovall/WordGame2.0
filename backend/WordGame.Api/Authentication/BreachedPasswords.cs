using System.Security.Cryptography;
using System.Text;

namespace WordGame.Api.Authentication;

// authentication.md §2 blocklist: the Pwned Passwords k-anonymity range API. Only the first 5 hex characters of the
// SHA-1 hash leave the server. Any failure fails open (logged, never blocks registration or a password change).
internal interface IBreachedPasswordCheck
{
    Task<bool> IsBreachedAsync(string password, CancellationToken cancellationToken);
}

internal sealed class DisabledBreachedPasswordCheck : IBreachedPasswordCheck
{
    public Task<bool> IsBreachedAsync(string password, CancellationToken cancellationToken) => Task.FromResult(false);
}

internal sealed class PwnedPasswordsCheck(HttpClient client, ILogger<PwnedPasswordsCheck> logger) : IBreachedPasswordCheck
{
    internal static readonly Uri BaseAddress = new("https://api.pwnedpasswords.com/");

    public async Task<bool> IsBreachedAsync(string password, CancellationToken cancellationToken)
    {
#pragma warning disable CA5350 // SHA-1 is required by the k-anonymity protocol; it is a lookup key, not a security hash.
        var hash = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(password)));
#pragma warning restore CA5350
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "range/" + hash[..5]);
            request.Headers.Add("Add-Padding", "true");
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();
            using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(cancellationToken));
            var suffix = hash[5..];
            while (await reader.ReadLineAsync(cancellationToken) is { } line)
            {
                var separator = line.IndexOf(':', StringComparison.Ordinal);
                if (separator == 35 && line.AsSpan(0, 35).Equals(suffix, StringComparison.OrdinalIgnoreCase))
                {
                    // Padding entries have a count of 0.
                    return int.TryParse(line.AsSpan(36), out var count) && count > 0;
                }
            }
            return false;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or IOException &&
            !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Breached-password check unavailable ({Failure}); continuing without it", exception.GetType().Name);
            return false;
        }
    }

    internal static void Register(WebApplicationBuilder builder)
    {
        builder.Services.AddHttpClient<PwnedPasswordsCheck>(client =>
        {
            client.BaseAddress = BaseAddress;
            client.Timeout = TimeSpan.FromSeconds(3);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("WordGame-PasswordCheck");
        });
        // Read at resolution time, so configuration added by the host (and tests) applies.
        builder.Services.AddTransient<IBreachedPasswordCheck>(services =>
            services.GetRequiredService<IConfiguration>().GetValue("Passwords:BreachCheck:Enabled", true)
                ? services.GetRequiredService<PwnedPasswordsCheck>()
                : new DisabledBreachedPasswordCheck());
    }
}
