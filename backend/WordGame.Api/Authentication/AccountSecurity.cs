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
    // authentication.md §2: 15–128 characters, no composition rules. The breached-password check runs separately.
    internal const string PasswordRule = "Use a password of 15–128 characters. A passphrase works great.";
    internal const string BreachedPassword = "This password has appeared in a data breach. Choose a different one.";
    internal const string InvalidLogin = "Username or password is incorrect.";
    internal static bool ValidPassword(string? value) => value is not null && value.Length is >= 15 and <= 128;
    internal static bool ValidPassword(string? value, params string?[] identifiers) => ValidPassword(value) &&
        !identifiers.Any(identifier => identifier is not null && string.Equals(identifier.Trim(), value!.Trim(), StringComparison.OrdinalIgnoreCase));

    // Temporary lockout: 5 failures lock login for 15 minutes; escalation is left to the rate limiter.
    internal const int LockoutFailures = 5;
    internal static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);
    internal static bool LockedOut(PlayerAccount account, DateTimeOffset now) => account.LockedUntil > now;
    internal static PlayerAccount RecordFailure(PlayerAccount account, DateTimeOffset now) =>
        account.FailedLogins + 1 >= LockoutFailures
            ? account with { FailedLogins = 0, LockedUntil = now + LockoutDuration, Version = account.Version + 1 }
            : account with { FailedLogins = account.FailedLogins + 1, Version = account.Version + 1 };
    internal static PlayerAccount? ClearFailures(PlayerAccount account) =>
        account.FailedLogins == 0 && account.LockedUntil is null ? null
            : account with { FailedLogins = 0, LockedUntil = null, Version = account.Version + 1 };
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
            expiresAt == default || expiresAt == DateTimeOffset.MaxValue ? null : expiresAt, account.DisplayName);
    }

    internal static IResult Error(HttpContext context, int status, string message) =>
        TypedResults.Json(ApiProblems.Create(context, status, message), statusCode: status,
            contentType: "application/problem+json");

    // Login and step-up rotate the session: the previous one is revoked and a new account session is issued.
    // Persistent ("remember me"): 7-day sliding, 30-day absolute; otherwise a browser session with a 24 h absolute lifetime.
    internal static async Task<GuestSession> SignInAsync(HttpContext context, IGuestSessionStore sessions, Guid playerId,
        bool persistent = false)
    {
        var current = PlayerAuthentication.Session(context);
        if (current is not null) { await sessions.RevokeAsync(current.Id, SessionRevocationReason.Rotated, context.RequestAborted); }
        return await PlayerAuthentication.SignInAsync(context, sessions, playerId, PlayerSessionKind.Account, persistent);
    }

    internal static async Task SignOutAsync(HttpContext context, IGuestSessionStore sessions)
    {
        var current = PlayerAuthentication.Session(context);
        if (current is not null) { await sessions.RevokeAsync(current.Id, SessionRevocationReason.Logout, context.RequestAborted); }
        await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        context.Response.Headers.CacheControl = "no-store";
    }
}
