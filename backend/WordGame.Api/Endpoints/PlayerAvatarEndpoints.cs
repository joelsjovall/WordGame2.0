using System.Collections.Concurrent;
using System.Security.Claims;
using WordGame.Api.Authentication;
using WordGame.Application.Accounts;

namespace WordGame.Api.Endpoints;

// Resolves avatars for payloads. Lobby streams and game reads map players often, so stored avatars are cached;
// lobby and game sessions are already in-process, so a process cache stays consistent with them.
internal sealed class PlayerAvatarService(IPlayerAvatarStore store)
{
    private const int CacheLimit = 10_000;
    private readonly ConcurrentDictionary<Guid, PlayerAvatar?> cache = new();

    internal async Task<PlayerAvatar> GetAsync(Guid playerId, CancellationToken cancellationToken) =>
        (await GetManyAsync([playerId], cancellationToken))[playerId];

    internal async Task<IReadOnlyDictionary<Guid, PlayerAvatar>> GetManyAsync(IEnumerable<Guid> playerIds,
        CancellationToken cancellationToken)
    {
        var ids = playerIds.Distinct().ToArray();
        var missing = ids.Where(id => !cache.ContainsKey(id)).ToArray();
        if (missing.Length > 0)
        {
            var stored = await store.GetAsync(missing, cancellationToken);
            if (cache.Count + missing.Length > CacheLimit) { cache.Clear(); }
            foreach (var id in missing) { cache.TryAdd(id, stored.GetValueOrDefault(id)); }
        }
        return ids.ToDictionary(id => id, id => (cache.TryGetValue(id, out var avatar) ? avatar : null)
            ?? PlayerAvatarCatalog.ForNewPlayer(id));
    }

    internal async Task SetAsync(Guid playerId, PlayerAvatar avatar, CancellationToken cancellationToken)
    {
        await store.SetAsync(playerId, avatar, cancellationToken);
        cache[playerId] = avatar;
    }

    internal async Task RemoveAsync(Guid playerId, CancellationToken cancellationToken)
    {
        await store.RemoveAsync(playerId, cancellationToken);
        cache.TryRemove(playerId, out _);
    }

    // Guest linking Case C: the account's chosen avatar follows the account to the guest player, like its display name.
    internal async Task MoveAsync(Guid fromPlayerId, Guid toPlayerId, CancellationToken cancellationToken)
    {
        if ((await store.GetAsync([fromPlayerId], cancellationToken)).GetValueOrDefault(fromPlayerId) is not { } avatar) { return; }
        await SetAsync(toPlayerId, avatar, cancellationToken);
        await RemoveAsync(fromPlayerId, cancellationToken);
    }
}

internal static class PlayerAvatarEndpoints
{
    internal static void MapPlayerAvatarEndpoints(this WebApplication app)
    {
        app.MapGet("/api/v1/players/{playerId:guid}/avatar", GetAsync).RequireAuthorization()
            .WithTags("Players").WithName("GetPlayerAvatar").Produces<PlayerAvatar>().Produces(401);
        app.MapPut("/api/v1/players/me/avatar", SetAsync).RequireAuthorization()
            .AddEndpointFilter<SameOriginWriteFilter>().RequireRateLimiting(LobbyRateLimiting.Account)
            .WithTags("Players").WithName("SetPlayerAvatar").Produces<PlayerAvatar>()
            .Produces(400).Produces(401).Produces(429);
    }

    private static async Task<IResult> GetAsync(Guid playerId, PlayerAvatarService avatars, CancellationToken cancellationToken) =>
        TypedResults.Ok(await avatars.GetAsync(playerId, cancellationToken));

    // The player comes from the authenticated session only; there is no way to name another player here.
    private static async Task<IResult> SetAsync(PlayerAvatar avatar, HttpContext context,
        IPlayerAccountStore accounts, PlayerAvatarService avatars, CancellationToken cancellationToken)
    {
        var session = PlayerAuthentication.Session(context);
        if (session is null || !Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var playerId))
        { return TypedResults.Unauthorized(); }
        if (!PlayerAvatarCatalog.IsValid(avatar)) { return TypedResults.BadRequest(); }
        if ((await accounts.GetByPlayerIdAsync(playerId, cancellationToken))?.DeletionPendingAt is not null)
        { return TypedResults.Unauthorized(); }
        await avatars.SetAsync(playerId, avatar, cancellationToken);
        context.Response.Headers.CacheControl = "no-store";
        return TypedResults.Ok(avatar);
    }
}
