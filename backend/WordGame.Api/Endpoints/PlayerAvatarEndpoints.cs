using System.Collections.Concurrent;
using System.Security.Claims;
using WordGame.Api.Authentication;
using WordGame.Application.Accounts;

namespace WordGame.Api.Endpoints;

internal sealed class GuestAvatarStore(TimeProvider clock)
{
    private readonly ConcurrentDictionary<Guid, (PlayerAvatar Avatar, DateTimeOffset ExpiresAt)> avatars = new();
    internal PlayerAvatar? Get(Guid playerId)
    {
        if (!avatars.TryGetValue(playerId, out var item)) { return null; }
        if (item.ExpiresAt > clock.GetUtcNow()) { return item.Avatar; }
        avatars.TryRemove(playerId, out _);
        return null;
    }
    internal void Set(Guid playerId, PlayerAvatar avatar)
    {
        avatars[playerId] = (avatar, clock.GetUtcNow().AddDays(1));
        if (avatars.Count <= 10_000) { return; }
        foreach (var item in avatars)
        { if (item.Value.ExpiresAt <= clock.GetUtcNow()) { avatars.TryRemove(item.Key, out _); } }
    }
    internal void Remove(Guid playerId) => avatars.TryRemove(playerId, out _);
}

internal static class PlayerAvatarEndpoints
{
    internal static readonly PlayerAvatar Default = new("mint", "round", "short", "smile");
    private static readonly HashSet<string> Colors = ["mint", "peach", "lavender", "sky", "sunny", "rose"];
    private static readonly HashSet<string> Eyes = ["round", "happy", "sleepy", "wink"];
    private static readonly HashSet<string> Hair = ["short", "wave", "spiky", "bun", "none"];
    private static readonly HashSet<string> Mouth = ["smile", "grin", "open", "calm"];

    internal static void MapPlayerAvatarEndpoints(this WebApplication app)
    {
        app.MapGet("/api/v1/players/{playerId:guid}/avatar", GetAsync).RequireAuthorization()
            .WithTags("Players").WithName("GetPlayerAvatar").Produces<PlayerAvatar>().Produces(401);
        app.MapPut("/api/v1/players/me/avatar", SetAsync).RequireAuthorization()
            .AddEndpointFilter<SameOriginWriteFilter>().RequireRateLimiting(LobbyRateLimiting.Account)
            .WithTags("Players").WithName("SetPlayerAvatar").Produces<PlayerAvatar>()
            .Produces(400).Produces(401).Produces(409).Produces(429);
    }

    private static async Task<IResult> GetAsync(Guid playerId, IPlayerAccountStore accounts,
        GuestAvatarStore guests, CancellationToken cancellationToken)
    {
        var account = await accounts.GetByPlayerIdAsync(playerId, cancellationToken);
        return TypedResults.Ok(account?.Avatar ?? guests.Get(playerId) ?? Default);
    }

    private static async Task<IResult> SetAsync(PlayerAvatar avatar, HttpContext context,
        IPlayerAccountStore accounts, GuestAvatarStore guests, CancellationToken cancellationToken)
    {
        var session = PlayerAuthentication.Session(context);
        if (session is null || !Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var playerId))
        { return TypedResults.Unauthorized(); }
        if (!Colors.Contains(avatar.Color) || !Eyes.Contains(avatar.Eyes) ||
            !Hair.Contains(avatar.Hair) || !Mouth.Contains(avatar.Mouth))
        { return TypedResults.BadRequest(); }
        var account = await accounts.GetByPlayerIdAsync(playerId, cancellationToken);
        if (account is not null)
        {
            if (account.DeletionPendingAt is not null) { return TypedResults.Unauthorized(); }
            if (!await accounts.TryReplaceAsync(account with { Avatar = avatar, Version = account.Version + 1 },
                account.Version, cancellationToken)) { return TypedResults.Conflict(); }
        }
        else { guests.Set(playerId, avatar); }
        context.Response.Headers.CacheControl = "no-store";
        return TypedResults.Ok(avatar);
    }
}
