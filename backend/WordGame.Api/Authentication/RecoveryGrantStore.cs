using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace WordGame.Api.Authentication;

// The saved recovery code is a long-lived verified factor. This grant is short-lived and single-use.
internal sealed class RecoveryGrantStore(TimeProvider clock)
{
    private readonly ConcurrentDictionary<string, Grant> grants = new();
    private sealed record Grant(Guid PlayerId, long Version, string CodeHash, DateTimeOffset ExpiresAt);

    internal string Issue(Guid playerId, long version, string codeHash)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        grants[Hash(token)] = new Grant(playerId, version, codeHash, clock.GetUtcNow().AddMinutes(10));
        if (grants.Count > 10_000)
        {
            foreach (var pair in grants)
            {
                if (pair.Value.ExpiresAt <= clock.GetUtcNow()) { grants.TryRemove(pair.Key, out _); }
            }
        }
        return token;
    }

    internal static string Dummy() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    internal (Guid PlayerId, long Version, string CodeHash)? Consume(string? token)
    {
        if (token is null || token.Length != 64 || !token.All(Uri.IsHexDigit)) { return null; }
        if (!grants.TryRemove(Hash(token.ToUpperInvariant()), out var grant) || grant.ExpiresAt <= clock.GetUtcNow())
        { return null; }
        return (grant.PlayerId, grant.Version, grant.CodeHash);
    }

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(token)));
}
