using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using WordGame.Api.Contracts.V1;
using WordGame.Api.Errors;
using WordGame.Application.Accounts;
using WordGame.Application.Sessions;

namespace WordGame.Api.Authentication;

internal static partial class AccountSecurity
{
    private static readonly PasswordHasher<PlayerAccount> Passwords = new();
    // Login, recovery, password changes and deletion must not issue/revoke the same identity concurrently.
    internal static readonly SemaphoreSlim AuthMutationGate = new(1, 1);
    private static readonly PlayerAccount DummyAccount = CreateDummy();

    [GeneratedRegex("^[A-Za-z0-9_]{3,24}$", RegexOptions.CultureInvariant)]
    private static partial Regex UsernamePattern();

    internal static bool ValidUsername(string? value) => value is not null && UsernamePattern().IsMatch(value);
    internal static bool ValidPassword(string? value) => value is not null && value.Length is >= 12 and <= 128;
    internal static string Normalize(string username) => username.ToUpperInvariant();
    internal static string HashPassword(PlayerAccount account, string password) => Passwords.HashPassword(account, password);
    internal static bool VerifyPassword(PlayerAccount account, string password) =>
        Passwords.VerifyHashedPassword(account, account.PasswordHash, password) != PasswordVerificationResult.Failed;
    internal static void VerifyMissingAccountPassword(string password) =>
        _ = Passwords.VerifyHashedPassword(DummyAccount, DummyAccount.PasswordHash, password);

    private static PlayerAccount CreateDummy()
    {
        var empty = new PlayerAccount(Guid.Empty, Guid.Empty, "", "", "", DateTimeOffset.MinValue, [], null, 0);
        return empty with { PasswordHash = Passwords.HashPassword(empty, "unused-placeholder-password") };
    }

    internal static (string[] Plain, RecoveryCodeHash[] Hashed) NewRecoveryCodes()
    {
        var plain = Enumerable.Range(0, 8).Select(_ => Convert.ToHexString(RandomNumberGenerator.GetBytes(20))).ToArray();
        var expires = DateTimeOffset.MaxValue;
        return (plain, plain.Select(code => new RecoveryCodeHash(HashCode(code), expires)).ToArray());
    }

    internal static int FindRecoveryCode(PlayerAccount account, string? code, TimeProvider clock)
    {
        if (code is null || code.Length != 40 || !code.All(Uri.IsHexDigit)) { return -1; }
        var hash = Convert.FromHexString(HashCode(code.ToUpperInvariant()));
        for (var index = 0; index < account.RecoveryCodes.Count; index++)
        {
            var stored = account.RecoveryCodes[index];
            if (stored.ExpiresAt > clock.GetUtcNow() &&
                CryptographicOperations.FixedTimeEquals(hash, Convert.FromHexString(stored.Hash))) { return index; }
        }
        return -1;
    }

    private static string HashCode(string code) => Convert.ToHexString(SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(code)));

    internal static AccountResponse Response(PlayerAccount account)
    {
        var expiresAt = account.RecoveryCodes.Select(code => code.ExpiresAt).DefaultIfEmpty().Max();
        return new(account.PlayerId, account.Username, account.CreatedAt,
            account.RecoveryVerifiedAt is not null && expiresAt > TimeProvider.System.GetUtcNow(),
            expiresAt == default || expiresAt == DateTimeOffset.MaxValue ? null : expiresAt);
    }

    internal static IResult Error(HttpContext context, int status, string message) =>
        TypedResults.Json(ApiProblems.Create(context, status, message), statusCode: status,
            contentType: "application/problem+json");

    // Login and step-up rotate the session: the previous one is revoked and a new account session is issued.
    internal static async Task SignInAsync(HttpContext context, IGuestSessionStore sessions, Guid playerId)
    {
        var current = PlayerAuthentication.Session(context);
        if (current is not null) { await sessions.RevokeAsync(current.Id, SessionRevocationReason.Rotated, context.RequestAborted); }
        // Browser-session cookie with a 24 h absolute server lifetime; "remember me" arrives with F071.
        await PlayerAuthentication.SignInAsync(context, sessions, playerId, PlayerSessionKind.Account, persistent: false);
    }

    internal static async Task SignOutAsync(HttpContext context, IGuestSessionStore sessions)
    {
        var current = PlayerAuthentication.Session(context);
        if (current is not null) { await sessions.RevokeAsync(current.Id, SessionRevocationReason.Logout, context.RequestAborted); }
        await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        context.Response.Headers.CacheControl = "no-store";
    }
}
