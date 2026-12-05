using WordGame.Api.Contracts.V1;
using WordGame.Api.Endpoints;
using WordGame.Application.Accounts;
using WordGame.Domain;

namespace WordGame.Api.Mapping;

internal static class LobbyMapper
{
    internal static async Task<LobbyResponse> MapAsync(Lobby lobby, IServiceProvider services, CancellationToken cancellationToken) =>
        Map(lobby, services.GetRequiredService<TimeProvider>().GetUtcNow(),
            await services.GetRequiredService<PlayerAvatarService>().GetManyAsync(lobby.Players.Select(player => player.Id), cancellationToken));

    internal static LobbyResponse Map(Lobby lobby, DateTimeOffset serverTime, IReadOnlyDictionary<Guid, PlayerAvatar> avatars) => new(lobby.Id, lobby.Code.Value, lobby.HostPlayerId, lobby.Status switch
    {
        LobbyStatus.Waiting => ApiLobbyStatus.Waiting,
        LobbyStatus.Starting => ApiLobbyStatus.Starting,
        LobbyStatus.Started => ApiLobbyStatus.Started,
        LobbyStatus.Completed => ApiLobbyStatus.Completed,
        _ => ApiLobbyStatus.Closed
    },
        lobby.Players.Select(player => new LobbyPlayerResponse(player.Id, player.DisplayName,
            lobby.Roster.Members[player.Id].IsReady, lobby.Roster.Members[player.Id].IsConnected,
            avatars.GetValueOrDefault(player.Id) ?? PlayerAvatarCatalog.ForNewPlayer(player.Id))).ToArray(),
        Lobby.MinimumPlayers, lobby.Settings.MaximumPlayers, lobby.CreatedAt, lobby.ExpiresAt,
        lobby.Version.ToString(System.Globalization.CultureInfo.InvariantCulture),
        new LobbySettingsRequest(lobby.Settings.MaximumPlayers, lobby.Settings.RoundCount, lobby.Settings.ChallengeSeconds,
            lobby.Settings.AllowedDifficulties.Select(value => Enum.Parse<ApiCategoryDifficulty>(value.ToString())).ToArray(),
            lobby.Settings.AllowedCategoryIds, lobby.Settings.SealedOpening, lobby.Settings.SeriesLength), lobby.GameId,
        lobby.Status == LobbyStatus.Waiting && lobby.Roster.AllReady && lobby.Players.Count <= lobby.Settings.MaximumPlayers,
        lobby.StartsAt, serverTime, lobby.LastResult is { } result ? GameStateMapper.MapMatchResult(result) : null,
        lobby.SeriesResults.Count, lobby.Players.Select(player => new SeriesStandingResponse(player.Id, player.DisplayName,
            lobby.SeriesResults.Count(result => result.WinnerIds.Contains(player.Id)),
            lobby.SeriesResults.Sum(result => result.Standings.First(standing => standing.PlayerId == player.Id).Score))).ToArray());
}
